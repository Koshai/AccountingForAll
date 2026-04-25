using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public class InvoiceService : IInvoiceService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantService _tenantService;

    public InvoiceService(IDbContextFactory<AppDbContext> dbFactory, ITenantService tenantService)
    {
        _dbFactory = dbFactory;
        _tenantService = tenantService;
    }

    public async Task<List<InvoiceDto>> GetAllInvoicesAsync(InvoiceStatus? status = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Lines)
                .ThenInclude(l => l.Account)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(i => i.Status == status.Value);

        var invoices = await query
            .OrderByDescending(i => i.IssueDate)
            .ThenByDescending(i => i.Id)
            .ToListAsync(ct);

        return invoices.Select(MapToDto).ToList();
    }

    public async Task<InvoiceDto?> GetInvoiceByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var invoice = await db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Lines)
                .ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        return invoice is null ? null : MapToDto(invoice);
    }

    public async Task<InvoiceDto> CreateInvoiceAsync(CreateInvoiceDto dto, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        var issueDate = DateTimeUtcHelper.EnsureUtc(dto.IssueDate);
        var dueDate = DateTimeUtcHelper.EnsureUtc(dto.DueDate);

        if (dueDate < issueDate)
            throw new InvalidOperationException("Due date must be on or after issue date.");
        if (dto.TaxRate < 0 || dto.TaxRate > 100)
            throw new InvalidOperationException("Tax rate must be between 0 and 100.");
        if (dto.DiscountAmount < 0)
            throw new InvalidOperationException("Discount amount cannot be negative.");
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Invoice must include at least one line item.");

        if (dto.Lines.Any(l => string.IsNullOrWhiteSpace(l.Description)))
            throw new InvalidOperationException("Each invoice line must have a description.");
        if (dto.Lines.Any(l => l.Quantity <= 0))
            throw new InvalidOperationException("Invoice line quantity must be greater than zero.");
        if (dto.Lines.Any(l => l.UnitPrice < 0))
            throw new InvalidOperationException("Invoice line unit price cannot be negative.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsurePeriodOpenAsync(db, issueDate, ct);
        var customer = await db.Customers.FindAsync([dto.CustomerId], ct)
            ?? throw new KeyNotFoundException($"Customer with id {dto.CustomerId} not found.");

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
                throw new InvalidOperationException("One or more invoice line accounts are invalid for this company.");
        }

        var invoiceNumber = await GetNextInvoiceNumberAsync(ct);

        var lines = dto.Lines.Select(l => new InvoiceLine
        {
            Description = l.Description,
            Quantity = l.Quantity,
            UnitPrice = l.UnitPrice,
            Amount = l.Quantity * l.UnitPrice,
            AccountId = l.AccountId
        }).ToList();

        var subTotal = lines.Sum(l => l.Amount);
        if (dto.DiscountAmount > subTotal)
            throw new InvalidOperationException("Discount amount cannot exceed invoice subtotal.");
        var taxAmount = Math.Round(subTotal * dto.TaxRate / 100m, 2);
        var totalAmount = subTotal + taxAmount - dto.DiscountAmount;

        var invoice = new Invoice
        {
            InvoiceNumber = invoiceNumber,
            CustomerId = dto.CustomerId,
            IssueDate = issueDate,
            DueDate = dueDate,
            SubTotal = subTotal,
            TaxRate = dto.TaxRate,
            TaxAmount = taxAmount,
            DiscountAmount = dto.DiscountAmount,
            TotalAmount = totalAmount,
            AmountPaid = 0,
            Status = InvoiceStatus.Draft,
            Notes = dto.Notes,
            Terms = dto.Terms,
            Lines = lines
        };

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(ct);

        await CreateInvoiceJournalEntryAsync(db, invoice, ct);

        await db.Entry(invoice).Reference(i => i.Customer).LoadAsync(ct);
        await db.Entry(invoice).Collection(i => i.Lines).Query()
            .Include(l => l.Account)
            .LoadAsync(ct);

        return MapToDto(invoice);
    }

    public async Task<InvoiceDto> SendInvoiceAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var invoice = await db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Lines)
                .ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new KeyNotFoundException($"Invoice with id {id} not found.");

        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException($"Only Draft invoices can be sent. Current status: {invoice.Status}.");
        await EnsurePeriodOpenAsync(db, invoice.IssueDate, ct);

        invoice.Status = InvoiceStatus.Sent;
        await db.SaveChangesAsync(ct);

        return MapToDto(invoice);
    }

    public async Task RecordPaymentAsync(int invoiceId, decimal amount, PaymentMethod method, DateTime paymentDate, int? depositAccountId = null, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        paymentDate = DateTimeUtcHelper.EnsureUtc(paymentDate);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsurePeriodOpenAsync(db, DateTime.UtcNow, ct);
        var invoice = await db.Invoices
            .Include(i => i.JournalEntry)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, ct)
            ?? throw new KeyNotFoundException($"Invoice with id {invoiceId} not found.");

        if (invoice.Status == InvoiceStatus.Voided)
            throw new InvalidOperationException("Cannot record payment for a voided invoice.");

        if (amount <= 0)
            throw new InvalidOperationException("Payment amount must be greater than zero.");

        var balanceDue = invoice.TotalAmount - invoice.AmountPaid;
        if (amount > balanceDue)
            throw new InvalidOperationException($"Payment amount ({amount:C}) exceeds balance due ({balanceDue:C}).");

        var paymentNumber = await GetNextPaymentNumberAsync(db, ct);

        var payment = new Payment
        {
            PaymentNumber = paymentNumber,
            PaymentDate = paymentDate,
            Amount = amount,
            PaymentMethod = method,
            InvoiceId = invoiceId,
            DepositAccountId = depositAccountId
        };

        db.Payments.Add(payment);

        invoice.AmountPaid += amount;
        invoice.Status = invoice.AmountPaid >= invoice.TotalAmount
            ? InvoiceStatus.Paid
            : InvoiceStatus.PartiallyPaid;

        await db.SaveChangesAsync(ct);

        await CreatePaymentJournalEntryAsync(db, invoice, payment, ct);
    }

    public async Task VoidInvoiceAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var invoice = await db.Invoices
            .Include(i => i.JournalEntry)
            .FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new KeyNotFoundException($"Invoice with id {id} not found.");

        if (invoice.Status == InvoiceStatus.Voided)
            throw new InvalidOperationException("Invoice is already voided.");

        invoice.Status = InvoiceStatus.Voided;

        if (invoice.JournalEntry is not null && invoice.JournalEntry.Status != TransactionStatus.Voided)
        {
            invoice.JournalEntry.Status = TransactionStatus.Voided;
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<string> GetNextInvoiceNumberAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var lastNumber = await db.Invoices
            .Where(i => i.InvoiceNumber.StartsWith("INV-"))
            .OrderByDescending(i => i.InvoiceNumber)
            .Select(i => i.InvoiceNumber)
            .FirstOrDefaultAsync(ct);

        if (lastNumber is null)
            return "INV-00001";

        var numericPart = lastNumber["INV-".Length..];
        if (int.TryParse(numericPart, out var number))
            return $"INV-{(number + 1):D5}";

        return "INV-00001";
    }

    private async Task CreateInvoiceJournalEntryAsync(AppDbContext db, Invoice invoice, CancellationToken ct)
    {
        var arAccount = await db.Accounts
            .FirstOrDefaultAsync(a => a.IsSystemAccount && a.AccountType == AccountType.Asset
                && a.Name.Contains("Receivable"), ct)
            ?? throw new InvalidOperationException(
                "Cannot create invoice journal entry: no 'Accounts Receivable' system account found. Go to Chart of Accounts and ensure the system account exists and is active.");

        var defaultRevenueAccount = await db.Accounts
            .FirstOrDefaultAsync(a => a.IsSystemAccount && a.AccountType == AccountType.Revenue, ct)
            ?? throw new InvalidOperationException(
                "Cannot create invoice journal entry: no Revenue system account found. Go to Chart of Accounts and ensure a system revenue account exists and is active.");

        var salesTaxPayableAccount = invoice.TaxAmount > 0
            ? await db.Accounts.FirstOrDefaultAsync(a => a.IsSystemAccount
                && a.AccountType == AccountType.Liability
                && a.Name.Contains("Sales Tax", StringComparison.OrdinalIgnoreCase), ct)
            : null;

        if (invoice.TaxAmount > 0 && salesTaxPayableAccount is null)
            throw new InvalidOperationException(
                "Cannot create invoice journal entry: no 'Sales Tax Payable' system account found. Go to Chart of Accounts and ensure the account exists and is active.");

        var lastJeNumber = await db.JournalEntries
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .OrderByDescending(j => j.EntryNumber)
            .Select(j => j.EntryNumber)
            .FirstOrDefaultAsync(ct);
        var entryNumber = lastJeNumber is null ? "JE-00001"
            : int.TryParse(lastJeNumber["JE-".Length..], out var n) ? $"JE-{(n + 1):D5}" : "JE-00001";

        var revenueByAccount = invoice.Lines
            .GroupBy(l => l.AccountId ?? defaultRevenueAccount.Id)
            .Select(g => new { AccountId = g.Key, Amount = g.Sum(l => l.Amount) })
            .Where(g => g.Amount > 0)
            .ToList();

        var creditLines = revenueByAccount
            .Select(g => new JournalEntryLine
            {
                AccountId = g.AccountId,
                DebitAmount = 0,
                CreditAmount = g.Amount,
                Memo = $"Revenue - {invoice.InvoiceNumber}"
            })
            .ToList();

        if (invoice.TaxAmount > 0 && salesTaxPayableAccount is not null)
        {
            creditLines.Add(new JournalEntryLine
            {
                AccountId = salesTaxPayableAccount.Id,
                DebitAmount = 0,
                CreditAmount = invoice.TaxAmount,
                Memo = $"Sales tax payable - {invoice.InvoiceNumber}"
            });
        }

        if (invoice.DiscountAmount > 0)
        {
            var discountTarget = creditLines.FirstOrDefault(l => l.AccountId == defaultRevenueAccount.Id)
                ?? creditLines.FirstOrDefault();
            if (discountTarget is null)
                throw new InvalidOperationException("Cannot apply invoice discount because no revenue account line was produced.");

            discountTarget.CreditAmount -= invoice.DiscountAmount;
            if (discountTarget.CreditAmount < 0)
                throw new InvalidOperationException("Invoice discount exceeds available revenue credits.");
        }

        var entry = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = invoice.IssueDate,
            Description = $"Invoice {invoice.InvoiceNumber}",
            Reference = invoice.InvoiceNumber,
            Status = TransactionStatus.Posted,
            PostedAt = DateTime.UtcNow,
            SourceInvoiceId = invoice.Id,
            Lines = new List<JournalEntryLine>
            {
                new()
                {
                    AccountId = arAccount.Id,
                    DebitAmount = invoice.TotalAmount,
                    CreditAmount = 0,
                    Memo = $"AR - {invoice.InvoiceNumber}"
                }
            }
        };

        entry.Lines = entry.Lines.Concat(creditLines.Where(l => l.CreditAmount > 0)).ToList();

        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);
    }

    private async Task CreatePaymentJournalEntryAsync(AppDbContext db, Invoice invoice, Payment payment, CancellationToken ct)
    {
        Account? cashAccount = null;
        if (payment.DepositAccountId.HasValue)
        {
            cashAccount = await db.Accounts
                .FirstOrDefaultAsync(a => a.Id == payment.DepositAccountId.Value && a.AccountType == AccountType.Asset, ct);

            if (cashAccount is null)
                throw new InvalidOperationException("Selected deposit account is invalid or unavailable.");
        }

        cashAccount ??= await db.Accounts
            .FirstOrDefaultAsync(a => a.IsSystemAccount && a.AccountType == AccountType.Asset
                && a.Name.Contains("Cash"), ct)
            ?? throw new InvalidOperationException(
                "Cannot record payment journal entry: no 'Cash' system account found. Go to Chart of Accounts and ensure the system account exists and is active.");

        var arAccount = await db.Accounts
            .FirstOrDefaultAsync(a => a.IsSystemAccount && a.AccountType == AccountType.Asset
                && a.Name.Contains("Receivable"), ct)
            ?? throw new InvalidOperationException(
                "Cannot record payment journal entry: no 'Accounts Receivable' system account found. Go to Chart of Accounts and ensure the system account exists and is active.");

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
            Description = $"Payment received - Invoice {invoice.InvoiceNumber}",
            Reference = payment.PaymentNumber,
            Status = TransactionStatus.Posted,
            PostedAt = DateTime.UtcNow,
            SourceInvoiceId = invoice.Id,
            Lines =
            [
                new JournalEntryLine
                {
                    AccountId = cashAccount.Id,
                    DebitAmount = payment.Amount,
                    CreditAmount = 0,
                    Memo = $"Payment - {invoice.InvoiceNumber}"
                },
                new JournalEntryLine
                {
                    AccountId = arAccount.Id,
                    DebitAmount = 0,
                    CreditAmount = payment.Amount,
                    Memo = $"AR reduction - {invoice.InvoiceNumber}"
                }
            ]
        };

        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);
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

    private static InvoiceDto MapToDto(Invoice invoice) => new()
    {
        Id = invoice.Id,
        InvoiceNumber = invoice.InvoiceNumber,
        CustomerId = invoice.CustomerId,
        CustomerName = invoice.Customer?.Name ?? string.Empty,
        IssueDate = invoice.IssueDate,
        DueDate = invoice.DueDate,
        SubTotal = invoice.SubTotal,
        TaxRate = invoice.TaxRate,
        TaxAmount = invoice.TaxAmount,
        DiscountAmount = invoice.DiscountAmount,
        TotalAmount = invoice.TotalAmount,
        AmountPaid = invoice.AmountPaid,
        BalanceDue = invoice.BalanceDue,
        Status = invoice.Status,
        Notes = invoice.Notes,
        LastEmailAttemptAt = invoice.LastEmailAttemptAt,
        LastEmailSentAt = invoice.LastEmailSentAt,
        LastEmailRecipient = invoice.LastEmailRecipient,
        LastEmailStatus = invoice.LastEmailStatus,
        LastEmailError = invoice.LastEmailError,
        EmailSendCount = invoice.EmailSendCount,
        Lines = invoice.Lines.Select(l => new InvoiceLineDto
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
