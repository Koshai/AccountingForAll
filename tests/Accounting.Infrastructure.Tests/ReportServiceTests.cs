using Accounting.Infrastructure.Services;
using Accounting.Infrastructure.Tests.TestSupport;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class ReportServiceTests
{
    [Fact]
    public async Task GetTaxReportAsync_WhenToBeforeFrom_Throws()
    {
        var (factory, _, tenantId) = CreateFactory(nameof(GetTaxReportAsync_WhenToBeforeFrom_Throws));
        await SeedTenantAsync(factory, tenantId);

        var sut = new ReportService(factory);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.GetTaxReportAsync(
                new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)));
    }
}
