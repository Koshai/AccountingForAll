using Accounting.Application.DTOs;
using Accounting.Infrastructure.Services;
using Accounting.Infrastructure.Tests.TestSupport;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class JournalEntryServiceTests
{
    [Fact]
    public async Task CreateEntryAsync_WhenLineHasDebitAndCredit_Throws()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(CreateEntryAsync_WhenLineHasDebitAndCredit_Throws));
        await SeedTenantAsync(factory, tenantId);
        var cashId = await AddAccountAsync(factory, tenantId, "1000", "Cash", Domain.Enums.AccountType.Asset);
        var revenueId = await AddAccountAsync(factory, tenantId, "4000", "Sales", Domain.Enums.AccountType.Revenue);

        var sut = new JournalEntryService(factory, tenantService);
        var dto = new CreateJournalEntryDto
        {
            EntryDate = DateTime.UtcNow,
            Lines =
            [
                new CreateJournalEntryLineDto { AccountId = cashId, DebitAmount = 100, CreditAmount = 10 },
                new CreateJournalEntryLineDto { AccountId = revenueId, DebitAmount = 0, CreditAmount = 90 }
            ]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateEntryAsync(dto, "tester"));
    }
}
