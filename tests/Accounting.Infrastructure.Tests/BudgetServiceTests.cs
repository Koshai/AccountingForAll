using Accounting.Application.DTOs;
using Accounting.Infrastructure.Services;
using Accounting.Infrastructure.Tests.TestSupport;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class BudgetServiceTests
{
    [Fact]
    public async Task UpsertBudgetAsync_WhenAmountNegative_Throws()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(UpsertBudgetAsync_WhenAmountNegative_Throws));
        await SeedTenantAsync(factory, tenantId);
        var expenseAccountId = await AddAccountAsync(factory, tenantId, "6000", "Rent Expense", Domain.Enums.AccountType.Expense);

        var sut = new BudgetService(factory, tenantService);
        var dto = new CreateBudgetDto
        {
            AccountId = expenseAccountId,
            PeriodStart = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            PeriodEnd = new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc),
            Amount = -1
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.UpsertBudgetAsync(dto, "tester"));
    }
}
