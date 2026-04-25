using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public class BudgetService : IBudgetService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantService _tenantService;

    public BudgetService(IDbContextFactory<AppDbContext> dbFactory, ITenantService tenantService)
    {
        _dbFactory = dbFactory;
        _tenantService = tenantService;
    }

    public async Task<List<BudgetDto>> GetBudgetsAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        from = DateTimeUtcHelper.EnsureUtc(from);
        to = DateTimeUtcHelper.EnsureUtc(to);
        if (to < from)
            throw new InvalidOperationException("Budget period 'to' date must be on or after 'from' date.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var budgets = await db.Budgets
            .Include(b => b.Account)
            .Where(b => b.PeriodStart <= to && b.PeriodEnd >= from)
            .OrderBy(b => b.PeriodStart)
            .ThenBy(b => b.Account.AccountNumber)
            .ToListAsync(ct);

        return budgets.Select(MapToDto).ToList();
    }

    public async Task<BudgetDto> UpsertBudgetAsync(CreateBudgetDto dto, string createdBy, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        var periodStart = DateTimeUtcHelper.EnsureUtc(dto.PeriodStart);
        var periodEnd = DateTimeUtcHelper.EnsureUtc(dto.PeriodEnd);

        if (periodEnd < periodStart)
            throw new InvalidOperationException("Budget period end must be after start.");
        if (dto.Amount < 0)
            throw new InvalidOperationException("Budget amount cannot be negative.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Id == dto.AccountId, ct)
            ?? throw new KeyNotFoundException("Account not found.");

        if (account.AccountType is not AccountType.Expense and not AccountType.Revenue)
            throw new InvalidOperationException("Budgets are currently supported for Revenue and Expense accounts.");

        var budget = await db.Budgets
            .Include(b => b.Account)
            .FirstOrDefaultAsync(b => b.AccountId == dto.AccountId
                                      && b.PeriodStart == periodStart
                                      && b.PeriodEnd == periodEnd, ct);

        if (budget is null)
        {
            budget = new Budget
            {
                AccountId = dto.AccountId,
                PeriodStart = periodStart,
                PeriodEnd = periodEnd,
                Amount = dto.Amount,
                Notes = dto.Notes,
                CreatedBy = createdBy
            };
            db.Budgets.Add(budget);
        }
        else
        {
            budget.Amount = dto.Amount;
            budget.Notes = dto.Notes;
        }

        await db.SaveChangesAsync(ct);
        await db.Entry(budget).Reference(b => b.Account).LoadAsync(ct);
        return MapToDto(budget);
    }

    public async Task DeleteBudgetAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var budget = await db.Budgets.FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new KeyNotFoundException("Budget not found.");

        db.Budgets.Remove(budget);
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<BudgetVarianceDto>> GetBudgetVarianceAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        from = DateTimeUtcHelper.EnsureUtc(from);
        to = DateTimeUtcHelper.EnsureUtc(to);
        if (to < from)
            throw new InvalidOperationException("Variance period 'to' date must be on or after 'from' date.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var budgets = await db.Budgets
            .Include(b => b.Account)
            .Where(b => b.PeriodStart <= to && b.PeriodEnd >= from)
            .ToListAsync(ct);

        var accountIds = budgets.Select(b => b.AccountId).Distinct().ToList();

        var actuals = await db.JournalEntryLines
            .Where(l => accountIds.Contains(l.AccountId)
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate >= from
                && l.JournalEntry.EntryDate <= to)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debits = g.Sum(x => x.DebitAmount), Credits = g.Sum(x => x.CreditAmount) })
            .ToListAsync(ct);

        var actualLookup = actuals.ToDictionary(x => x.AccountId, x => (x.Debits, x.Credits));

        var rows = budgets
            .GroupBy(b => new { b.AccountId, b.Account.AccountNumber, b.Account.Name, b.Account.AccountType })
            .Select(g =>
            {
                var budgetAmount = g.Sum(x => x.Amount);
                var totals = actualLookup.GetValueOrDefault(g.Key.AccountId, (0m, 0m));
                var actualAmount = g.Key.AccountType == AccountType.Revenue
                    ? totals.Item2 - totals.Item1
                    : totals.Item1 - totals.Item2;

                return new BudgetVarianceDto
                {
                    AccountId = g.Key.AccountId,
                    AccountNumber = g.Key.AccountNumber,
                    AccountName = g.Key.Name,
                    BudgetAmount = budgetAmount,
                    ActualAmount = actualAmount
                };
            })
            .OrderBy(r => r.AccountNumber)
            .ToList();

        return rows;
    }

    private static BudgetDto MapToDto(Budget budget) => new()
    {
        Id = budget.Id,
        AccountId = budget.AccountId,
        AccountNumber = budget.Account.AccountNumber,
        AccountName = budget.Account.Name,
        PeriodStart = budget.PeriodStart,
        PeriodEnd = budget.PeriodEnd,
        Amount = budget.Amount,
        Notes = budget.Notes,
        CreatedBy = budget.CreatedBy
    };
}
