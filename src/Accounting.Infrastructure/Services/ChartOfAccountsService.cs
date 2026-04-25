using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public class ChartOfAccountsService : IChartOfAccountsService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantService _tenantService;

    public ChartOfAccountsService(IDbContextFactory<AppDbContext> dbFactory, ITenantService tenantService)
    {
        _dbFactory = dbFactory;
        _tenantService = tenantService;
    }

    public async Task<List<AccountDto>> GetAllAccountsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var accounts = await db.Accounts
            .Include(a => a.ParentAccount)
            .OrderBy(a => a.AccountNumber)
            .ToListAsync(ct);

        var balances = await GetAllAccountBalancesAsync(ct);

        return accounts.Select(a => MapToDto(a, balances.GetValueOrDefault(a.Id))).ToList();
    }

    public async Task<List<AccountDto>> GetAccountsByTypeAsync(AccountType type, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var accounts = await db.Accounts
            .Include(a => a.ParentAccount)
            .Where(a => a.AccountType == type)
            .OrderBy(a => a.AccountNumber)
            .ToListAsync(ct);

        var balances = await GetAllAccountBalancesAsync(ct);

        return accounts.Select(a => MapToDto(a, balances.GetValueOrDefault(a.Id))).ToList();
    }

    public async Task<AccountDto?> GetAccountByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var account = await db.Accounts
            .Include(a => a.ParentAccount)
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (account is null) return null;

        var balance = await GetAccountBalanceAsync(id, null, ct);
        return MapToDto(account, balance);
    }

    public async Task<AccountDto> CreateAccountAsync(CreateAccountDto dto, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var exists = await db.Accounts.AnyAsync(a => a.AccountNumber == dto.AccountNumber, ct);
        if (exists)
            throw new InvalidOperationException($"Account number '{dto.AccountNumber}' already exists.");

        if (dto.ParentAccountId.HasValue)
        {
            var parent = await db.Accounts.FindAsync([dto.ParentAccountId.Value], ct)
                ?? throw new KeyNotFoundException($"Parent account with id {dto.ParentAccountId.Value} not found.");

            if (parent.AccountType != dto.AccountType)
                throw new InvalidOperationException(
                    $"Parent account '{parent.Name}' is of type {parent.AccountType}, but you selected {dto.AccountType}. A sub-account must have the same type as its parent.");
        }

        var account = new Account
        {
            AccountNumber = dto.AccountNumber,
            Name = dto.Name,
            Description = dto.Description,
            AccountType = dto.AccountType,
            ParentAccountId = dto.ParentAccountId,
            OpeningBalance = dto.OpeningBalance,
            IsActive = true,
            IsSystemAccount = false
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);

        await db.Entry(account).Reference(a => a.ParentAccount).LoadAsync(ct);
        return MapToDto(account, account.OpeningBalance);
    }

    public async Task<AccountDto> UpdateAccountAsync(UpdateAccountDto dto, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var account = await db.Accounts
            .Include(a => a.ParentAccount)
            .FirstOrDefaultAsync(a => a.Id == dto.Id, ct)
            ?? throw new KeyNotFoundException($"Account with id {dto.Id} not found.");

        if (account.IsSystemAccount && !dto.IsActive)
            throw new InvalidOperationException(
                $"'{account.Name}' is a system account and cannot be deactivated because invoices, bills, and payments depend on it.");

        account.Name = dto.Name;
        account.Description = dto.Description;
        account.IsActive = dto.IsActive;

        await db.SaveChangesAsync(ct);

        var balance = await GetAccountBalanceAsync(account.Id, null, ct);
        return MapToDto(account, balance);
    }

    public async Task ToggleAccountActiveAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var account = await db.Accounts.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Account with id {id} not found.");

        if (account.IsSystemAccount && account.IsActive)
            throw new InvalidOperationException(
                $"'{account.Name}' is a system account and cannot be deactivated because invoices, bills, and payments depend on it.");

        account.IsActive = !account.IsActive;
        await db.SaveChangesAsync(ct);
    }

    public async Task<decimal> GetAccountBalanceAsync(int accountId, DateTime? asOfDate = null, CancellationToken ct = default)
    {
        asOfDate = DateTimeUtcHelper.EnsureUtc(asOfDate);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var account = await db.Accounts.FindAsync([accountId], ct)
            ?? throw new KeyNotFoundException($"Account with id {accountId} not found.");

        var query = db.JournalEntryLines
            .Where(l => l.AccountId == accountId && l.JournalEntry.Status == TransactionStatus.Posted);

        if (asOfDate.HasValue)
            query = query.Where(l => l.JournalEntry.EntryDate <= asOfDate.Value);

        var totals = await query
            .GroupBy(_ => 1)
            .Select(g => new { Debits = g.Sum(l => l.DebitAmount), Credits = g.Sum(l => l.CreditAmount) })
            .FirstOrDefaultAsync(ct);

        var debits = totals?.Debits ?? 0m;
        var credits = totals?.Credits ?? 0m;

        var movementBalance = account.IncreasedByDebit
            ? debits - credits
            : credits - debits;

        return account.OpeningBalance + movementBalance;
    }

    private async Task<Dictionary<int, decimal>> GetAllAccountBalancesAsync(CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var accountTypes = await db.Accounts
            .Select(a => new { a.Id, a.AccountType, a.OpeningBalance })
            .ToListAsync(ct);

        var lineTotals = await db.JournalEntryLines
            .Where(l => l.JournalEntry.Status == TransactionStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debits = g.Sum(l => l.DebitAmount), Credits = g.Sum(l => l.CreditAmount) })
            .ToListAsync(ct);

        var totalsByAccount = lineTotals.ToDictionary(x => x.AccountId, x => (x.Debits, x.Credits));

        return accountTypes.ToDictionary(
            a => a.Id,
            a =>
            {
                var (debits, credits) = totalsByAccount.GetValueOrDefault(a.Id, (0m, 0m));
                bool increasedByDebit = a.AccountType is AccountType.Asset or AccountType.Expense;
                var movement = increasedByDebit ? debits - credits : credits - debits;
                return a.OpeningBalance + movement;
            });
    }

    private static AccountDto MapToDto(Account account, decimal currentBalance) => new()
    {
        Id = account.Id,
        AccountNumber = account.AccountNumber,
        Name = account.Name,
        Description = account.Description,
        AccountType = account.AccountType,
        ParentAccountId = account.ParentAccountId,
        ParentAccountName = account.ParentAccount?.Name,
        OpeningBalance = account.OpeningBalance,
        CurrentBalance = currentBalance,
        IsActive = account.IsActive,
        IsSystemAccount = account.IsSystemAccount
    };
}
