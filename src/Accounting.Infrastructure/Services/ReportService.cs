using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public class ReportService : IReportService
{
    private const string SampleEntryPrefix = "SJE-";
    private const string SampleMarker = "[SampleData:SweetCrumbs]";
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public ReportService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<FinancialReportDto> GetProfitAndLossAsync(DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default)
    {
        from = DateTimeUtcHelper.EnsureUtc(from);
        to = DateTimeUtcHelper.EnsureUtc(to);
        if (to < from)
            throw new InvalidOperationException("'To' date must be on or after 'from' date for Profit & Loss.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var accounts = await db.Accounts
            .Where(a => a.AccountType == AccountType.Revenue || a.AccountType == AccountType.Expense)
            .OrderBy(a => a.AccountNumber)
            .ToListAsync(ct);

        var accountIds = accounts.Select(a => a.Id).ToList();

        var lineTotals = await db.JournalEntryLines
            .Where(l => accountIds.Contains(l.AccountId)
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate >= from
                && l.JournalEntry.EntryDate <= to
                && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)))
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debits = g.Sum(l => l.DebitAmount), Credits = g.Sum(l => l.CreditAmount) })
            .ToListAsync(ct);

        var totalsByAccount = lineTotals.ToDictionary(x => x.AccountId, x => (x.Debits, x.Credits));

        var revenueLines = new List<ReportLineDto>();
        var expenseLines = new List<ReportLineDto>();

        decimal totalRevenue = 0;
        decimal totalExpenses = 0;

        foreach (var account in accounts)
        {
            var (debits, credits) = totalsByAccount.GetValueOrDefault(account.Id, (0m, 0m));
            // Revenue increases with credits
            var balance = account.AccountType == AccountType.Revenue
                ? credits - debits
                : debits - credits;

            if (account.AccountType == AccountType.Revenue)
            {
                totalRevenue += balance;
                revenueLines.Add(new ReportLineDto
                {
                    AccountNumber = account.AccountNumber,
                    AccountName = account.Name,
                    Balance = balance
                });
            }
            else
            {
                totalExpenses += balance;
                expenseLines.Add(new ReportLineDto
                {
                    AccountNumber = account.AccountNumber,
                    AccountName = account.Name,
                    Balance = balance
                });
            }
        }

        var netIncome = totalRevenue - totalExpenses;

        return new FinancialReportDto
        {
            ReportName = "Profit & Loss Statement",
            AsOfDate = to,
            FromDate = from,
            ToDate = to,
            Sections =
            [
                new ReportSectionDto { Title = "Revenue", Lines = revenueLines, SectionTotal = totalRevenue },
                new ReportSectionDto { Title = "Expenses", Lines = expenseLines, SectionTotal = totalExpenses }
            ],
            GrandTotal = netIncome
        };
    }

    public async Task<FinancialReportDto> GetBalanceSheetAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default)
    {
        asOfDate = DateTimeUtcHelper.EnsureUtc(asOfDate);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var accounts = await db.Accounts
            .Where(a => a.AccountType == AccountType.Asset
                || a.AccountType == AccountType.Liability
                || a.AccountType == AccountType.Equity)
            .OrderBy(a => a.AccountNumber)
            .ToListAsync(ct);

        var accountIds = accounts.Select(a => a.Id).ToList();

        var lineTotals = await db.JournalEntryLines
            .Where(l => accountIds.Contains(l.AccountId)
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate <= asOfDate
                && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)))
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debits = g.Sum(l => l.DebitAmount), Credits = g.Sum(l => l.CreditAmount) })
            .ToListAsync(ct);

        var totalsByAccount = lineTotals.ToDictionary(x => x.AccountId, x => (x.Debits, x.Credits));

        var retainedEarnings = await CalculateRetainedEarningsAsync(db, asOfDate, includeSampleData, ct);

        var assetLines = new List<ReportLineDto>();
        var liabilityLines = new List<ReportLineDto>();
        var equityLines = new List<ReportLineDto>();

        decimal totalAssets = 0;
        decimal totalLiabilities = 0;
        decimal totalEquity = 0;

        foreach (var account in accounts)
        {
            var (debits, credits) = totalsByAccount.GetValueOrDefault(account.Id, (0m, 0m));
            var balance = account.IncreasedByDebit
                ? account.OpeningBalance + debits - credits
                : account.OpeningBalance + credits - debits;

            switch (account.AccountType)
            {
                case AccountType.Asset:
                    totalAssets += balance;
                    assetLines.Add(new ReportLineDto { AccountNumber = account.AccountNumber, AccountName = account.Name, Balance = balance });
                    break;
                case AccountType.Liability:
                    totalLiabilities += balance;
                    liabilityLines.Add(new ReportLineDto { AccountNumber = account.AccountNumber, AccountName = account.Name, Balance = balance });
                    break;
                case AccountType.Equity:
                    totalEquity += balance;
                    equityLines.Add(new ReportLineDto { AccountNumber = account.AccountNumber, AccountName = account.Name, Balance = balance });
                    break;
            }
        }

        equityLines.Add(new ReportLineDto
        {
            AccountNumber = string.Empty,
            AccountName = "Retained Earnings",
            Balance = retainedEarnings
        });
        totalEquity += retainedEarnings;

        return new FinancialReportDto
        {
            ReportName = "Balance Sheet",
            AsOfDate = asOfDate,
            Sections =
            [
                new ReportSectionDto { Title = "Assets", Lines = assetLines, SectionTotal = totalAssets },
                new ReportSectionDto { Title = "Liabilities", Lines = liabilityLines, SectionTotal = totalLiabilities },
                new ReportSectionDto { Title = "Equity", Lines = equityLines, SectionTotal = totalEquity }
            ],
            GrandTotal = totalAssets - (totalLiabilities + totalEquity)
        };
    }

    public async Task<GeneralLedgerDto> GetGeneralLedgerAsync(int accountId, DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default)
    {
        if (accountId <= 0)
            throw new InvalidOperationException("A valid account must be selected.");
        from = DateTimeUtcHelper.EnsureUtc(from);
        to = DateTimeUtcHelper.EnsureUtc(to);
        if (to < from)
            throw new InvalidOperationException("'To' date must be on or after 'from' date for General Ledger.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var account = await db.Accounts.FindAsync([accountId], ct)
            ?? throw new KeyNotFoundException($"Account with id {accountId} not found.");

        var openingBalanceTotals = await db.JournalEntryLines
            .Where(l => l.AccountId == accountId
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate < from
                && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)))
            .GroupBy(_ => 1)
            .Select(g => new { Debits = g.Sum(l => l.DebitAmount), Credits = g.Sum(l => l.CreditAmount) })
            .FirstOrDefaultAsync(ct);

        var openingDebits = openingBalanceTotals?.Debits ?? 0m;
        var openingCredits = openingBalanceTotals?.Credits ?? 0m;
        var openingBalance = account.IncreasedByDebit
            ? account.OpeningBalance + openingDebits - openingCredits
            : account.OpeningBalance + openingCredits - openingDebits;

        var lines = await db.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.AccountId == accountId
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate >= from
                && l.JournalEntry.EntryDate <= to
                && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)))
            .OrderBy(l => l.JournalEntry.EntryDate)
            .ThenBy(l => l.JournalEntry.Id)
            .ToListAsync(ct);

        var transactions = new List<LedgerTransactionDto>();
        var runningBalance = openingBalance;

        foreach (var line in lines)
        {
            var movement = account.IncreasedByDebit
                ? line.DebitAmount - line.CreditAmount
                : line.CreditAmount - line.DebitAmount;

            runningBalance += movement;

            transactions.Add(new LedgerTransactionDto
            {
                Date = line.JournalEntry.EntryDate,
                EntryNumber = line.JournalEntry.EntryNumber,
                Description = line.JournalEntry.Description,
                Debit = line.DebitAmount,
                Credit = line.CreditAmount,
                RunningBalance = runningBalance
            });
        }

        return new GeneralLedgerDto
        {
            AccountId = accountId,
            AccountNumber = account.AccountNumber,
            AccountName = account.Name,
            OpeningBalance = openingBalance,
            ClosingBalance = runningBalance,
            Transactions = transactions
        };
    }

    public async Task<TaxReportDto> GetTaxReportAsync(DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default)
    {
        from = DateTimeUtcHelper.EnsureUtc(from);
        to = DateTimeUtcHelper.EnsureUtc(to);
        if (to < from)
            throw new InvalidOperationException("'To' date must be on or after 'from' date for Tax Reporting.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var invoices = await db.Invoices
            .Where(i => i.IssueDate >= from
                        && i.IssueDate <= to
                        && i.Status != InvoiceStatus.Voided
                        && (includeSampleData || !(i.Notes ?? string.Empty).Contains(SampleMarker)))
            .Select(i => new
            {
                i.IssueDate,
                i.SubTotal,
                i.TaxAmount
            })
            .ToListAsync(ct);

        var bills = await db.Bills
            .Where(b => b.BillDate >= from
                        && b.BillDate <= to
                        && b.Status != BillStatus.Voided
                        && (includeSampleData || !(b.Notes ?? string.Empty).Contains(SampleMarker)))
            .Select(b => new
            {
                b.BillDate,
                b.SubTotal,
                b.TaxAmount
            })
            .ToListAsync(ct);

        var monthStart = new DateTime(from.Year, from.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var monthEnd = new DateTime(to.Year, to.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var monthly = new List<TaxReportMonthDto>();
        for (var cursor = monthStart; cursor <= monthEnd; cursor = cursor.AddMonths(1))
        {
            var next = cursor.AddMonths(1);
            var invoiceMonth = invoices.Where(i => i.IssueDate >= cursor && i.IssueDate < next).ToList();
            var billMonth = bills.Where(b => b.BillDate >= cursor && b.BillDate < next).ToList();

            monthly.Add(new TaxReportMonthDto
            {
                Month = cursor.ToString("MMM yyyy"),
                TaxableSales = invoiceMonth.Sum(i => i.SubTotal),
                SalesTaxCollected = invoiceMonth.Sum(i => i.TaxAmount),
                TaxablePurchases = billMonth.Sum(b => b.SubTotal),
                PurchaseTaxPaid = billMonth.Sum(b => b.TaxAmount)
            });
        }

        return new TaxReportDto
        {
            FromDate = from,
            ToDate = to,
            TaxableSales = invoices.Sum(i => i.SubTotal),
            SalesTaxCollected = invoices.Sum(i => i.TaxAmount),
            TaxablePurchases = bills.Sum(b => b.SubTotal),
            PurchaseTaxPaid = bills.Sum(b => b.TaxAmount),
            MonthlyBreakdown = monthly
        };
    }

    public async Task<TrialBalanceDto> GetTrialBalanceAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default)
    {
        asOfDate = DateTimeUtcHelper.EnsureUtc(asOfDate);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var accounts = await db.Accounts.OrderBy(a => a.AccountNumber).ToListAsync(ct);
        var accountIds = accounts.Select(a => a.Id).ToList();
        var totals = await db.JournalEntryLines
            .Where(l => accountIds.Contains(l.AccountId)
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate <= asOfDate
                && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)))
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debits = g.Sum(x => x.DebitAmount), Credits = g.Sum(x => x.CreditAmount) })
            .ToListAsync(ct);

        var map = totals.ToDictionary(x => x.AccountId, x => (x.Debits, x.Credits));
        var lines = new List<TrialBalanceLineDto>();
        foreach (var account in accounts)
        {
            var (debits, credits) = map.GetValueOrDefault(account.Id, (0m, 0m));
            var balance = account.IncreasedByDebit
                ? account.OpeningBalance + debits - credits
                : account.OpeningBalance + credits - debits;
            if (balance >= 0)
                lines.Add(new TrialBalanceLineDto { AccountNumber = account.AccountNumber, AccountName = account.Name, Debit = balance, Credit = 0m });
            else
                lines.Add(new TrialBalanceLineDto { AccountNumber = account.AccountNumber, AccountName = account.Name, Debit = 0m, Credit = Math.Abs(balance) });
        }

        return new TrialBalanceDto
        {
            AsOfDate = asOfDate,
            Lines = lines,
            TotalDebits = lines.Sum(l => l.Debit),
            TotalCredits = lines.Sum(l => l.Credit)
        };
    }

    public Task<AgingReportDto> GetAccountsReceivableAgingAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default) =>
        BuildAgingReportAsync(asOfDate, true, includeSampleData, ct);

    public Task<AgingReportDto> GetAccountsPayableAgingAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default) =>
        BuildAgingReportAsync(asOfDate, false, includeSampleData, ct);

    public async Task<DashboardDto> GetDashboardAsync(bool includeSampleData = false, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;
        var startOfYear = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var startOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var cashAccountIds = await db.Accounts
            .Where(a => a.AccountType == AccountType.Asset && a.Name.Contains("Cash"))
            .Select(a => a.Id)
            .ToListAsync(ct);

        var arAccountIds = await db.Accounts
            .Where(a => a.AccountType == AccountType.Asset && a.Name.Contains("Receivable"))
            .Select(a => a.Id)
            .ToListAsync(ct);

        var apAccountIds = await db.Accounts
            .Where(a => a.AccountType == AccountType.Liability && a.Name.Contains("Payable"))
            .Select(a => a.Id)
            .ToListAsync(ct);

        var totalCash = await CalculateAccountGroupBalanceAsync(db, cashAccountIds, true, null, includeSampleData, ct);
        var totalReceivables = await CalculateAccountGroupBalanceAsync(db, arAccountIds, true, null, includeSampleData, ct);
        var totalPayables = await CalculateAccountGroupBalanceAsync(db, apAccountIds, false, null, includeSampleData, ct);
        var netIncome = await CalculateNetIncomeAsync(db, startOfYear, now, includeSampleData, ct);

        var overdueInvoiceCount = await db.Invoices
            .CountAsync(i => i.DueDate < now
                && i.Status != InvoiceStatus.Paid
                && i.Status != InvoiceStatus.Voided
                && (includeSampleData || !(i.Notes ?? string.Empty).Contains(SampleMarker)), ct);

        var overdueBillCount = await db.Bills
            .CountAsync(b => b.DueDate < now
                && b.Status != BillStatus.Paid
                && b.Status != BillStatus.Voided
                && (includeSampleData || !(b.Notes ?? string.Empty).Contains(SampleMarker)), ct);

        var recentEntries = await db.JournalEntries
            .Where(j => j.Status == TransactionStatus.Posted)
            .Where(j => includeSampleData || !j.EntryNumber.StartsWith(SampleEntryPrefix))
            .OrderByDescending(j => j.EntryDate)
            .ThenByDescending(j => j.Id)
            .Take(10)
            .Select(j => new RecentTransactionDto
            {
                Date = j.EntryDate,
                Description = j.Description ?? j.EntryNumber,
                Amount = j.Lines.Sum(l => l.DebitAmount),
                Type = "Journal Entry"
            })
            .ToListAsync(ct);

        var monthlyTrend = await GetMonthlyTrendAsync(db, 12, includeSampleData, ct);

        return new DashboardDto
        {
            TotalCash = totalCash,
            TotalReceivables = totalReceivables,
            TotalPayables = totalPayables,
            NetIncome = netIncome,
            OverdueInvoiceCount = overdueInvoiceCount,
            OverdueBillCount = overdueBillCount,
            RecentTransactions = recentEntries,
            MonthlyTrend = monthlyTrend
        };
    }

    private async Task<decimal> CalculateRetainedEarningsAsync(AppDbContext db, DateTime asOfDate, bool includeSampleData, CancellationToken ct)
    {
        var revenueAndExpenseIds = await db.Accounts
            .Where(a => a.AccountType == AccountType.Revenue || a.AccountType == AccountType.Expense)
            .Select(a => new { a.Id, a.AccountType })
            .ToListAsync(ct);

        if (!revenueAndExpenseIds.Any())
            return 0m;

        var ids = revenueAndExpenseIds.Select(a => a.Id).ToList();

        var lineTotals = await db.JournalEntryLines
            .Where(l => ids.Contains(l.AccountId)
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate <= asOfDate
                && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)))
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debits = g.Sum(l => l.DebitAmount), Credits = g.Sum(l => l.CreditAmount) })
            .ToListAsync(ct);

        decimal retained = 0;
        foreach (var account in revenueAndExpenseIds)
        {
            var totals = lineTotals.FirstOrDefault(t => t.AccountId == account.Id);
            var debits = totals?.Debits ?? 0m;
            var credits = totals?.Credits ?? 0m;

            retained += account.AccountType == AccountType.Revenue
                ? credits - debits
                : -(debits - credits);
        }

        return retained;
    }

    private async Task<decimal> CalculateAccountGroupBalanceAsync(
        AppDbContext db,
        List<int> accountIds,
        bool increasedByDebit,
        DateTime? asOfDate,
        bool includeSampleData,
        CancellationToken ct)
    {
        if (!accountIds.Any()) return 0m;

        var openingBalances = await db.Accounts
            .Where(a => accountIds.Contains(a.Id))
            .SumAsync(a => a.OpeningBalance, ct);

        var query = db.JournalEntryLines
            .Where(l => accountIds.Contains(l.AccountId)
                        && l.JournalEntry.Status == TransactionStatus.Posted
                        && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)));

        if (asOfDate.HasValue)
            query = query.Where(l => l.JournalEntry.EntryDate <= asOfDate.Value);

        var totals = await query
            .GroupBy(_ => 1)
            .Select(g => new { Debits = g.Sum(l => l.DebitAmount), Credits = g.Sum(l => l.CreditAmount) })
            .FirstOrDefaultAsync(ct);

        var debits = totals?.Debits ?? 0m;
        var credits = totals?.Credits ?? 0m;

        return increasedByDebit
            ? openingBalances + debits - credits
            : openingBalances + credits - debits;
    }

    private async Task<decimal> CalculateNetIncomeAsync(AppDbContext db, DateTime from, DateTime to, bool includeSampleData, CancellationToken ct)
    {
        var revenueIds = await db.Accounts
            .Where(a => a.AccountType == AccountType.Revenue)
            .Select(a => a.Id)
            .ToListAsync(ct);

        var expenseIds = await db.Accounts
            .Where(a => a.AccountType == AccountType.Expense)
            .Select(a => a.Id)
            .ToListAsync(ct);

        if (!revenueIds.Any() && !expenseIds.Any()) return 0m;

        var allIds = revenueIds.Concat(expenseIds).ToList();

        var lineTotals = await db.JournalEntryLines
            .Where(l => allIds.Contains(l.AccountId)
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate >= from
                && l.JournalEntry.EntryDate <= to
                && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)))
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Debits = g.Sum(l => l.DebitAmount), Credits = g.Sum(l => l.CreditAmount) })
            .ToListAsync(ct);

        var totalRevenue = lineTotals
            .Where(t => revenueIds.Contains(t.AccountId))
            .Sum(t => t.Credits - t.Debits);

        var totalExpenses = lineTotals
            .Where(t => expenseIds.Contains(t.AccountId))
            .Sum(t => t.Debits - t.Credits);

        return totalRevenue - totalExpenses;
    }

    private async Task<List<MonthlyRevenueExpenseDto>> GetMonthlyTrendAsync(AppDbContext db, int months, bool includeSampleData, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var revenueIds = await db.Accounts
            .Where(a => a.AccountType == AccountType.Revenue)
            .Select(a => a.Id)
            .ToListAsync(ct);

        var expenseIds = await db.Accounts
            .Where(a => a.AccountType == AccountType.Expense)
            .Select(a => a.Id)
            .ToListAsync(ct);

        var from = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-(months - 1));
        var allIds = revenueIds.Concat(expenseIds).ToList();

        var lines = await db.JournalEntryLines
            .Where(l => allIds.Contains(l.AccountId)
                && l.JournalEntry.Status == TransactionStatus.Posted
                && l.JournalEntry.EntryDate >= from
                && (includeSampleData || !l.JournalEntry.EntryNumber.StartsWith(SampleEntryPrefix)))
            .Select(l => new
            {
                l.AccountId,
                l.JournalEntry.EntryDate,
                l.DebitAmount,
                l.CreditAmount
            })
            .ToListAsync(ct);

        var result = new List<MonthlyRevenueExpenseDto>();

        for (var i = months - 1; i >= 0; i--)
        {
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-i);
            var monthEnd = monthStart.AddMonths(1).AddTicks(-1);

            var monthLines = lines.Where(l => l.EntryDate >= monthStart && l.EntryDate <= monthEnd).ToList();

            var revenue = monthLines
                .Where(l => revenueIds.Contains(l.AccountId))
                .Sum(l => l.CreditAmount - l.DebitAmount);

            var expenses = monthLines
                .Where(l => expenseIds.Contains(l.AccountId))
                .Sum(l => l.DebitAmount - l.CreditAmount);

            result.Add(new MonthlyRevenueExpenseDto
            {
                Month = monthStart.ToString("MMM yyyy"),
                Revenue = revenue,
                Expenses = expenses
            });
        }

        return result;
    }

    private async Task<AgingReportDto> BuildAgingReportAsync(DateTime asOfDate, bool receivable, bool includeSampleData, CancellationToken ct)
    {
        asOfDate = DateTimeUtcHelper.EnsureUtc(asOfDate);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var lines = receivable
            ? await db.Invoices
                .Where(i => i.Status != InvoiceStatus.Paid && i.Status != InvoiceStatus.Voided && i.IssueDate <= asOfDate)
                .Where(i => includeSampleData || !(i.Notes ?? string.Empty).Contains(SampleMarker))
                .Select(i => new { Name = i.Customer != null ? i.Customer.Name : "Unknown Customer", DueDate = i.DueDate, Balance = i.TotalAmount - i.AmountPaid })
                .ToListAsync(ct)
            : await db.Bills
                .Where(b => b.Status != BillStatus.Paid && b.Status != BillStatus.Voided && b.BillDate <= asOfDate)
                .Where(b => includeSampleData || !(b.Notes ?? string.Empty).Contains(SampleMarker))
                .Select(b => new { Name = b.Vendor != null ? b.Vendor.Name : "Unknown Vendor", DueDate = b.DueDate, Balance = b.TotalAmount - b.AmountPaid })
                .ToListAsync(ct);

        var grouped = lines.GroupBy(x => x.Name).Select(g =>
        {
            var row = new AgingLineDto { Name = g.Key };
            foreach (var item in g)
            {
                var age = (asOfDate.Date - item.DueDate.Date).Days;
                if (age <= 0) row.Current += item.Balance;
                else if (age <= 30) row.Days1To30 += item.Balance;
                else if (age <= 60) row.Days31To60 += item.Balance;
                else if (age <= 90) row.Days61To90 += item.Balance;
                else row.DaysOver90 += item.Balance;
            }
            return row;
        }).OrderBy(x => x.Name).ToList();

        return new AgingReportDto
        {
            AsOfDate = asOfDate,
            Lines = grouped,
            Current = grouped.Sum(x => x.Current),
            Days1To30 = grouped.Sum(x => x.Days1To30),
            Days31To60 = grouped.Sum(x => x.Days31To60),
            Days61To90 = grouped.Sum(x => x.Days61To90),
            DaysOver90 = grouped.Sum(x => x.DaysOver90)
        };
    }
}
