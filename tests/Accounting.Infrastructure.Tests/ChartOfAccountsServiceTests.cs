using Accounting.Application.DTOs;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Services;
using Accounting.Infrastructure.Tests.TestSupport;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class ChartOfAccountsServiceTests
{
    [Fact]
    public async Task CreateAccountAsync_WhenAccountNumberDuplicate_Throws()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(CreateAccountAsync_WhenAccountNumberDuplicate_Throws));
        await SeedTenantAsync(factory, tenantId);
        await AddAccountAsync(factory, tenantId, "1000", "Cash", AccountType.Asset);

        var sut = new ChartOfAccountsService(factory, tenantService);
        var dto = new CreateAccountDto
        {
            AccountNumber = "1000",
            Name = "Duplicate Cash",
            AccountType = AccountType.Asset
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateAccountAsync(dto));
    }
}
