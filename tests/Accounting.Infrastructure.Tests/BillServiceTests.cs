using Accounting.Application.DTOs;
using Accounting.Domain.Entities;
using Accounting.Infrastructure.Services;
using Accounting.Infrastructure.Tests.TestSupport;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class BillServiceTests
{
    [Fact]
    public async Task CreateBillAsync_WhenNoLines_Throws()
    {
        var (factory, _, tenantId) = CreateFactory(nameof(CreateBillAsync_WhenNoLines_Throws));
        await SeedTenantAsync(factory, tenantId);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Vendors.Add(new Vendor { TenantId = tenantId, Name = "Vendor A", Email = "vendor@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new BillService(factory);
        var dto = new CreateBillDto
        {
            VendorId = 1,
            BillDate = DateTime.UtcNow,
            DueDate = DateTime.UtcNow.AddDays(10),
            TaxRate = 0,
            Lines = []
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateBillAsync(dto));
    }
}
