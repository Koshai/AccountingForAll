using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Accounting.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Tests.TestSupport;

internal static class TestDb
{
    public static (IDbContextFactory<AppDbContext> Factory, TestTenantService TenantService, Guid TenantId) CreateFactory(string name)
    {
        var tenantId = Guid.NewGuid();
        var tenantService = new TestTenantService(tenantId);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"{name}-{Guid.NewGuid()}")
            .Options;

        return (new TestDbContextFactory(options, tenantService), tenantService, tenantId);
    }

    public static async Task SeedTenantAsync(IDbContextFactory<AppDbContext> factory, Guid tenantId)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Tenants.Add(new Tenant
        {
            Id = tenantId,
            CompanyName = "Test Co",
            TenantType = TenantType.Company,
            Currency = "USD",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    public static async Task<int> AddAccountAsync(
        IDbContextFactory<AppDbContext> factory,
        Guid tenantId,
        string number,
        string name,
        AccountType type,
        bool isSystem = false)
    {
        await using var db = await factory.CreateDbContextAsync();
        var account = new Account
        {
            TenantId = tenantId,
            AccountNumber = number,
            Name = name,
            AccountType = type,
            IsActive = true,
            IsSystemAccount = isSystem
        };
        db.Accounts.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    public sealed class TestDbContextFactory : IDbContextFactory<AppDbContext>
    {
        private readonly DbContextOptions<AppDbContext> _options;
        private readonly ITenantService _tenantService;

        public TestDbContextFactory(DbContextOptions<AppDbContext> options, ITenantService tenantService)
        {
            _options = options;
            _tenantService = tenantService;
        }

        public AppDbContext CreateDbContext() => new(_options, _tenantService);

        public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    public sealed class TestTenantService : ITenantService
    {
        private Guid _currentTenantId;
        private TenantRole _currentTenantRole = TenantRole.Owner;

        public TestTenantService(Guid tenantId) => _currentTenantId = tenantId;

        public Guid GetCurrentTenantId() => _currentTenantId;

        public void SetCurrentTenantId(Guid tenantId) => _currentTenantId = tenantId;

        public TenantRole GetCurrentTenantRole() => _currentTenantRole;

        public void SetCurrentTenantRole(TenantRole role) => _currentTenantRole = role;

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
