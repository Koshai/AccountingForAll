using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public class BillService : IBillService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantService _tenantService;

    public BillService(IDbContextFactory<AppDbContext> dbFactory, ITenantService tenantService)
    {
        _dbFactory = dbFactory;
        _tenantService = tenantService;
    }

    public async Task<List<BillDto>> GetAllBillsAsync(BillStatus? status = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.Bills
            .Include(b => b.Vendor)
            .Include(b => b.Lines)
                .ThenInclude(l => l.Account)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(b => b.Status == status.Value);

        var bills = await query
            .OrderByDescending(b => b.BillDate)
            .ThenByDescending(b => b.Id)
            .ToListAsync(ct);

        return bills.Select(MapToDto).ToList();
    }

    public async Task<BillDto?> GetBillByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var bill = await db.Bills
            .Include(b => b.Vendor)
            .Include(b => b.Lines)
                .ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        return bill is null ? null : MapToDto(bill);
    }

    public async Task<BillDto> CreateBillAsync(CreateBillDto dto, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        var billDate = DateTimeUtcHelper.EnsureUtc(dto.BillDate);
        var dueDate = DateTimeUtcHelper.EnsureUtc(dto.DueDate);

        if (dueDate < billDate)
            throw new InvalidOperationException("Due date must be on or after bill date.");
        if (dto.TaxRate < 0 || dto.TaxRate > 100)
            throw new InvalidOperationException("Tax rate must be between 0 and 100.");
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Bill must include at least one line item.");

        if (dto.Lines.Any(l => string.IsNullOrWhiteSpace(l.Description)))
            throw new InvalidOperationException("Each bill line must have a description.");
        if (dto.Lines.Any(l => l.Quantity <= 0))
            throw new InvalidOperationException("Bill line quantity must be greater than zero.");
        if (dto.Lines.Any(l => l.UnitPrice < 0))
            throw new InvalidOperationException("Bill line unit price cannot be negative.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsurePeriodOpenAsync(db, billDate, ct);
        var vendor = await db.Vendors.FindAsync([dto.VendorId], ct)
            ?? throw new KeyNotFoundException($"Vendor with id {dto.VendorId} not found.");

        var selectedAccountIds = dto.Lines
            .Where(l => l.AccountId.HasValue)
            .Select(l => l.AccountId!.Value)
            .Distinct()
            .ToList();
        if (selectedAccountIds.Count > 0)
        {
            var validAccountIds = await db.Accounts
                .Where(a => selectedAccountIds.Contains(a.Id))
                .Select(a => a.Id)
                .ToListAsync(ct);
            if (selectedAccountIds.Except(validAccountIds).Any())
                throw new InvalidOperationException("One or more bill line accounts are invalid for this company.");
        }

        var billNumber = await GetNextBillNumberAsync(db, ct);

        var lines = dto.Lines.Select(l => new BillLine
        {
            Description = l.Description,
            Quantity = l.Quantity,
            UnitPrice = l.UnitPrice,
            Amount = l.Quantity * l.UnitPrice,
            AccountId = l.AccountId
        }).ToList();

        var subTotal = lines.Sum(l => l.Amount);
        var taxAmount = Math.Round(subTotal * dto.TaxRate / 100m, 2);
        var totalAmount = subTotal + taxAmount;

        var bill = new Bill
        {
            BillNumber = billNumber,
            VendorId = dto.VendorId,
            BillDate = billDate,
            DueDate = dueDate,
            SubTotal = subTotal,
            TaxRate = dto.TaxRate,
            TaxAmount = taxAmount,
            TotalAmount = totalAmount,
            AmountPaid = 0,
            Status = BillStatus.Draft,
            Notes = dto.Notes,
            ReferenceNumber = dto.ReferenceNumber,
            Lines = lines
        };

        db.Bills.Add(bill);
        await db.SaveChangesAsync(ct);

        await CreateBillJournalEntryAsync(db, bill, ct);

        await db.Entry(bill).Reference(b => b.Vendor).LoadAsync(ct);
        await db.Entry(bill).Collection(b => b.Lines).Query()
            .Include(l => l.Account)
            .LoadAsync(ct);

        return MapToDto(bill);
    }

    public async Task<BillDto> ReceiveBillAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var bill = await db.Bills
            .Include(b => b.Vendor)
            .Include(b => b.Lines)
                .ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new KeyNotFoundException($"Bill with id {id} not found.");

        if (bill.Status != BillStatus.Draft)
            throw new InvalidOperationException($"Only Draft bills can be marked as received. Current status: {bill.Status}.");
        await EnsurePeriodOpenAsync(db, bill.BillDate, ct);

        bill.Status = BillStatus.Received;
        await db.SaveChangesAsync(ct);

        return MapToDto(bill);
    }

    public async Task RecordPaymentAsync(int billId, decimal amount, PaymentMethod method, DateTime paymentDate, int? depositAccountId = null, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        paymentDate = DateTimeUtcHelper.EnsureUtc(paymentDate);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsurePeriodOpenAsync(db, DateTime.UtcNow, ct);
        var bill = await db.Bills
            .Include(b => b.JournalEntry)
            .FirstOrDefaultAsync(b => b.Id == billId, ct)
            ?? throw new KeyNotFoundException($"Bill with id {billId} not found.");

        if (bill.Status == BillStatus.Voided)
            throw new InvalidOperationException("Cannot record payment for a voided bill.");

        if (amount <= 0)
            throw new InvalidOperationException("Payment amount must be greater than zero.");

        var balanceDue = bill.TotalAmount - bill.AmountPaid;
        if (amount > balanceDue)
            throw new InvalidOperationException($"Payment amount ({amount:C}) exceeds balance due ({balanceDue:C}).");

        var paymentNumber = await GetNextPaymentNumberAsync(db, ct);

        var payment = new Payment
        {
            PaymentNumber = paymentNumber,
            PaymentDate = paymentDate,
            Amount = amount,
            PaymentMethod = method,
            BillId = billId,
            DepositAccountId = depositAccountId
        };

        db.Payments.Add(payment);

        bill.AmountPaid += amount;
        bill.Status = bill.AmountPaid >= bill.TotalAmount
            ? BillStatus.Paid
            : BillStatus.PartiallyPaid;

        await db.SaveChangesAsync(ct);

        await CreatePaymentJournalEntryAsync(db, bill, payment, ct);
    }

    public async Task VoidBillAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var bill = await db.Bills
            .Include(b => b.JournalEntry)
            .FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new KeyNotFoundException($"Bill with id {id} not found.");

        if (bill.Status == BillStatus.Voided)
            throw new InvalidOperationException("Bill is already voided.");

        bill.Status = BillStatus.Voided;

        if (bill.JournalEntry is not null && bill.JournalEntry.Status != TransactionStatus.Voided)
        {
            bill.JournalEntry.Status = TransactionStatus.Voided;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task CreateBillJournalEntryAsync(AppDbContext db, Bill bill, CancellationToken ct)
    {
        var apAccount = await db.Accounts
            .FirstOrDefaultAsync(a => a.IsSystemAccount && a.AccountType == AccountType.Liability
                && a.Name.Contains("Payable"), ct)
            ?? throw new InvalidOperationException(
                "Cannot create bill journal entry: no 'Accounts Payable' system account found. Go to Chart of Accounts and ensure the system account exists and is active.");

        var lineAccountIds = bill.Lines
            .Where(l => l.AccountId.HasValue)
            .Select(l => l.AccountId!.Value)
            .Distinct()
            .ToList();

        var expenseAccounts = await db.Accounts
            .Where(a => lineAccountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, ct);

        var lastJeNumber = await db.JournalEntries
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .OrderByDescending(j => j.EntryNumber)
            .Select(j => j.EntryNumber)
            .FirstOrDefaultAsync(ct);
        var entryNumber = lastJeNumber is null ? "JE-00001"
            : int.TryParse(lastJeNumber["JE-".Length..], out var n) ? $"JE-{(n + 1):D5}" : "JE-00001";

        var entryLines = new List<JournalEntryLine>();

        foreach (var billLine in bill.Lines)
        {
            var accountId = billLine.AccountId.HasValue && expenseAccounts.ContainsKey(billLine.AccountId.Value)
                ? billLine.AccountId.Value
                : (await db.Accounts.FirstOrDefaultAsync(a => a.IsSystemAccount && a.AccountType == AccountType.Expense, ct))?.Id;

            if (accountId is null)
                continue;

            entryLines.Add(new JournalEntryLine
            {
                AccountId = accountId.Value,
                DebitAmount = billLine.Amount,
                CreditAmount = 0,
                Memo = billLine.Description
            });
        }

        if (!entryLines.Any())
            return;

        if (bill.TaxAmount > 0)
        {
            var firstExpenseLine = entryLines.FirstOrDefault();
            if (firstExpenseLine is null)
                throw new InvalidOperationException("Cannot post bill tax because no expense account lines were generated.");
            firstExpenseLine.DebitAmount += bill.TaxAmount;
        }

        entryLines.Add(new JournalEntryLine
        {
            AccountId = apAccount.Id,
            DebitAmount = 0,
            CreditAmount = bill.TotalAmount,
            Memo = $"AP - {bill.BillNumber}"
        });

        var entry = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = bill.BillDate,
            Description = $"Bill {bill.BillNumber}",
            Reference = bill.BillNumber,
            Status = TransactionStatus.Posted,
            PostedAt = DateTime.UtcNow,
            SourceBillId = bill.Id,
            Lines = entryLines
        };

        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);
    }

    private async Task CreatePaymentJournalEntryAsync(AppDbContext db, Bill bill, Payment payment, CancellationToken ct)
    {
        Account? cashAccount = null;
        if (payment.DepositAccountId.HasValue)
        {
            cashAccount = await db.Accounts
                .FirstOrDefaultAsync(a => a.Id == payment.DepositAccountId.Value && a.AccountType == AccountType.Asset, ct);

            if (cashAccount is null)
                throw new InvalidOperationException("Selected payment account is invalid or unavailable.");
        }

        cashAccount ??= await db.Accounts
            .FirstOrDefaultAsync(a => a.IsSystemAccount && a.AccountType == AccountType.Asset
                && a.Name.Contains("Cash"), ct)
            ?? throw new InvalidOperationException(
                "Cannot record bill payment journal entry: no 'Cash' system account found. Go to Chart of Accounts and ensure the system account exists and is active.");

        var apAccount = await db.Accounts
            .FirstOrDefaultAsync(a => a.IsSystemAccount && a.AccountType == AccountType.Liability
                && a.Name.Contains("Payable"), ct)
            ?? throw new InvalidOperationException(
                "Cannot record bill payment journal entry: no 'Accounts Payable' system account found. Go to Chart of Accounts and ensure the system account exists and is active.");

        var lastJeNumber = await db.JournalEntries
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .OrderByDescending(j => j.EntryNumber)
            .Select(j => j.EntryNumber)
            .FirstOrDefaultAsync(ct);
        var entryNumber = lastJeNumber is null ? "JE-00001"
            : int.TryParse(lastJeNumber["JE-".Length..], out var n) ? $"JE-{(n + 1):D5}" : "JE-00001";

        var entry = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = payment.PaymentDate,
            Description = $"Payment to vendor - Bill {bill.BillNumber}",
            Reference = payment.PaymentNumber,
            Status = TransactionStatus.Posted,
            PostedAt = DateTime.UtcNow,
            SourceBillId = bill.Id,
            Lines =
            [
                new JournalEntryLine
                {
                    AccountId = apAccount.Id,
                    DebitAmount = payment.Amount,
                    CreditAmount = 0,
                    Memo = $"AP reduction - {bill.BillNumber}"
                },
                new JournalEntryLine
                {
                    AccountId = cashAccount.Id,
                    DebitAmount = 0,
                    CreditAmount = payment.Amount,
                    Memo = $"Payment - {bill.BillNumber}"
                }
            ]
        };

        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);
    }

    private async Task<string> GetNextBillNumberAsync(AppDbContext db, CancellationToken ct)
    {
        var lastNumber = await db.Bills
            .Where(b => b.BillNumber.StartsWith("BILL-"))
            .OrderByDescending(b => b.BillNumber)
            .Select(b => b.BillNumber)
            .FirstOrDefaultAsync(ct);

        if (lastNumber is null)
            return "BILL-00001";

        var numericPart = lastNumber["BILL-".Length..];
        if (int.TryParse(numericPart, out var number))
            return $"BILL-{(number + 1):D5}";

        return "BILL-00001";
    }

    private async Task<string> GetNextPaymentNumberAsync(AppDbContext db, CancellationToken ct)
    {
        var lastNumber = await db.Payments
            .Where(p => p.PaymentNumber.StartsWith("PAY-"))
            .OrderByDescending(p => p.PaymentNumber)
            .Select(p => p.PaymentNumber)
            .FirstOrDefaultAsync(ct);

        if (lastNumber is null)
            return "PAY-00001";

        var numericPart = lastNumber["PAY-".Length..];
        if (int.TryParse(numericPart, out var number))
            return $"PAY-{(number + 1):D5}";

        return "PAY-00001";
    }

    private static BillDto MapToDto(Bill bill) => new()
    {
        Id = bill.Id,
        BillNumber = bill.BillNumber,
        VendorId = bill.VendorId,
        VendorName = bill.Vendor?.Name ?? string.Empty,
        BillDate = bill.BillDate,
        DueDate = bill.DueDate,
        SubTotal = bill.SubTotal,
        TaxRate = bill.TaxRate,
        TaxAmount = bill.TaxAmount,
        TotalAmount = bill.TotalAmount,
        AmountPaid = bill.AmountPaid,
        BalanceDue = bill.BalanceDue,
        Status = bill.Status,
        Notes = bill.Notes,
        Lines = bill.Lines.Select(l => new BillLineDto
        {
            Id = l.Id,
            Description = l.Description,
            Quantity = l.Quantity,
            UnitPrice = l.UnitPrice,
            Amount = l.Amount,
            AccountId = l.AccountId,
            AccountName = l.Account?.Name
        }).ToList()
    };

    private static async Task EnsurePeriodOpenAsync(AppDbContext db, DateTime date, CancellationToken ct)
    {
        var inClosedPeriod = await db.FiscalPeriods
            .AnyAsync(p => p.IsClosed && p.StartDate <= date && p.EndDate >= date, ct);
        if (inClosedPeriod)
            throw new InvalidOperationException("This date falls in a closed fiscal period. Ask an owner/admin to reopen it or use an open period date.");
    }
}
