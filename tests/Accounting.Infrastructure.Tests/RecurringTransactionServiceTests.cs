using Accounting.Application.DTOs;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Services;
using Accounting.Infrastructure.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class RecurringTransactionServiceTests
{
    [Fact]
    public async Task CreateJournalTemplateAsync_WhenAccountMissing_Throws()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(CreateJournalTemplateAsync_WhenAccountMissing_Throws));
        await SeedTenantAsync(factory, tenantId);

        var journalService = new JournalEntryService(factory, tenantService);
        var sut = new RecurringTransactionService(factory, journalService, tenantService, NullLogger<RecurringTransactionService>.Instance);

        var dto = new CreateRecurringTemplateDto
        {
            Name = "Monthly Entry",
            Frequency = RecurringFrequency.Monthly,
            StartDate = DateTime.UtcNow.Date,
            JournalTemplate = new RecurringJournalTemplateDto
            {
                Description = "Test",
                Lines =
                [
                    new RecurringJournalTemplateLineDto { AccountId = 9999, DebitAmount = 100 },
                    new RecurringJournalTemplateLineDto { AccountId = 9998, CreditAmount = 100 }
                ]
            }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateJournalTemplateAsync(dto, "tester"));
    }
}
