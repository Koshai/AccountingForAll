using Accounting.Application.DTOs;
using Accounting.Domain.Entities;
using Accounting.Infrastructure.Services;
using Accounting.Infrastructure.Tests.TestSupport;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class InvoiceServiceTests
{
    [Fact]
    public async Task CreateInvoiceAsync_WhenDueDateBeforeIssueDate_Throws()
    {
        var (factory, _, tenantId) = CreateFactory(nameof(CreateInvoiceAsync_WhenDueDateBeforeIssueDate_Throws));
        await SeedTenantAsync(factory, tenantId);

        await AddAccountAsync(factory, tenantId, "1100", "Accounts Receivable", Domain.Enums.AccountType.Asset, isSystem: true);
        await AddAccountAsync(factory, tenantId, "4000", "Sales Revenue", Domain.Enums.AccountType.Revenue, isSystem: true);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Customers.Add(new Customer { TenantId = tenantId, Name = "Customer A", Email = "a@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new InvoiceService(factory);
        var dto = new CreateInvoiceDto
        {
            CustomerId = 1,
            IssueDate = new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            TaxRate = 0,
            Lines = [new CreateInvoiceLineDto { Description = "Work", Quantity = 1, UnitPrice = 100 }]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateInvoiceAsync(dto));
    }
}
