using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Accounting.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QuestPDF.Infrastructure;

namespace Accounting.Domain.Tests;

public class InvoicePdfServiceTests
{
    public InvoicePdfServiceTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Fact]
    public async Task GenerateInvoicePdfAsync_WhenInvoiceMissing_ThrowsKeyNotFoundException()
    {
        var tenantId = Guid.NewGuid();
        var tenantService = new TestTenantService(tenantId);
        var factory = CreateFactory(nameof(GenerateInvoicePdfAsync_WhenInvoiceMissing_ThrowsKeyNotFoundException), tenantService);
        var config = BuildConfig();
        var sut = new InvoicePdfService(factory, config);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.GenerateInvoicePdfAsync(999));
    }

    [Fact]
    public async Task GenerateInvoicePdfAsync_WhenInvoiceExists_ReturnsPdfResult()
    {
        var tenantId = Guid.NewGuid();
        var tenantService = new TestTenantService(tenantId);
        var factory = CreateFactory(nameof(GenerateInvoicePdfAsync_WhenInvoiceExists_ReturnsPdfResult), tenantService);
        var config = BuildConfig();

        await SeedInvoiceDataAsync(factory, tenantId);

        var sut = new InvoicePdfService(factory, config);
        var result = await sut.GenerateInvoicePdfAsync(1);

        Assert.NotNull(result);
        Assert.Equal("application/pdf", result.ContentType);
        Assert.Equal("invoice-INV-00001.pdf", result.FileName);
        Assert.NotNull(result.Content);
        Assert.NotEmpty(result.Content);
    }

    private static IConfiguration BuildConfig()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Pdf:AppName"] = "LedgerLite",
                ["Pdf:FooterText"] = "Thanks"
            })
            .Build();
    }

    private static async Task SeedInvoiceDataAsync(IDbContextFactory<AppDbContext> factory, Guid tenantId)
    {
        await using var db = await factory.CreateDbContextAsync();

        var tenant = new Tenant
        {
            Id = tenantId,
            CompanyName = "Sweet Crumbs Bakery",
            Currency = "USD",
            Address = "123 Main Street",
            Email = "hello@sweetcrumbs.com"
        };
        db.Tenants.Add(tenant);

        var customer = new Customer
        {
            Id = 1,
            TenantId = tenantId,
            Name = "Walk-In Customer",
            Email = "customer@example.com",
            Address = "44 Customer Lane"
        };
        db.Customers.Add(customer);

        var invoice = new Invoice
        {
            Id = 1,
            TenantId = tenantId,
            InvoiceNumber = "INV-00001",
            CustomerId = 1,
            IssueDate = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 2, 15, 0, 0, 0, DateTimeKind.Utc),
            SubTotal = 100m,
            TaxRate = 10m,
            TaxAmount = 10m,
            DiscountAmount = 0m,
            TotalAmount = 110m,
            AmountPaid = 0m,
            Status = InvoiceStatus.Sent,
            Lines =
            [
                new InvoiceLine
                {
                    Id = 1,
                    Description = "Cupcakes",
                    Quantity = 10,
                    UnitPrice = 10m,
                    Amount = 100m
                }
            ]
        };
        db.Invoices.Add(invoice);

        await db.SaveChangesAsync();
    }

    private static IDbContextFactory<AppDbContext> CreateFactory(string databaseName, ITenantService tenantService)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        return new TestDbContextFactory(options, tenantService);
    }

    private sealed class TestDbContextFactory : IDbContextFactory<AppDbContext>
    {
        private readonly DbContextOptions<AppDbContext> _options;
        private readonly ITenantService _tenantService;

        public TestDbContextFactory(DbContextOptions<AppDbContext> options, ITenantService tenantService)
        {
            _options = options;
            _tenantService = tenantService;
        }

        public AppDbContext CreateDbContext()
        {
            return new AppDbContext(_options, _tenantService);
        }

        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(CreateDbContext());
        }
    }

    private sealed class TestTenantService : ITenantService
    {
        private Guid _currentTenantId;
        private TenantRole _currentTenantRole = TenantRole.Owner;

        public TestTenantService(Guid tenantId)
        {
            _currentTenantId = tenantId;
        }

        public Guid GetCurrentTenantId() => _currentTenantId;

        public void SetCurrentTenantId(Guid tenantId)
        {
            _currentTenantId = tenantId;
        }

        public TenantRole GetCurrentTenantRole() => _currentTenantRole;

        public void SetCurrentTenantRole(TenantRole role)
        {
            _currentTenantRole = role;
        }

        public void EnsureCanMutate()
        {
            if (_currentTenantRole == TenantRole.Viewer)
                throw new InvalidOperationException("Viewer role cannot mutate data.");
        }

        public Task<Tenant> CreateTenantAsync(string companyName, TenantType tenantType = TenantType.Company, string currency = "USD", BusinessType businessType = BusinessType.General)
        {
            return Task.FromResult(new Tenant
            {
                Id = Guid.NewGuid(),
                CompanyName = companyName,
                TenantType = tenantType,
                Currency = currency
            });
        }
    }
}
