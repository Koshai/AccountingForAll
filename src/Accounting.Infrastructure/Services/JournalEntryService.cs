using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public class JournalEntryService : IJournalEntryService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantService _tenantService;

    public JournalEntryService(IDbContextFactory<AppDbContext> dbFactory, ITenantService tenantService)
    {
        _dbFactory = dbFactory;
        _tenantService = tenantService;
    }

    public async Task<List<JournalEntryDto>> GetAllEntriesAsync(DateTime? from = null, DateTime? to = null, CancellationToken ct = default)
    {
        from = DateTimeUtcHelper.EnsureUtc(from);
        to = DateTimeUtcHelper.EnsureUtc(to);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.JournalEntries
            .Include(j => j.Lines)
                .ThenInclude(l => l.Account)
            .AsQueryable();

        if (from.HasValue)
            query = query.Where(j => j.EntryDate >= from.Value);

        if (to.HasValue)
            query = query.Where(j => j.EntryDate <= to.Value);

        var entries = await query
            .OrderByDescending(j => j.EntryDate)
            .ThenByDescending(j => j.Id)
            .ToListAsync(ct);

        return entries.Select(MapToDto).ToList();
    }

    public async Task<JournalEntryDto?> GetEntryByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entry = await db.JournalEntries
            .Include(j => j.Lines)
                .ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(j => j.Id == id, ct);

        return entry is null ? null : MapToDto(entry);
    }

    public async Task<JournalEntryDto> CreateEntryAsync(CreateJournalEntryDto dto, string createdBy, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        if (dto.Lines is null || dto.Lines.Count < 2)
            throw new InvalidOperationException("A journal entry must have at least two lines.");

        var entryDate = DateTimeUtcHelper.EnsureUtc(dto.EntryDate);
        var lines = dto.Lines;

        if (lines.Any(l => l.AccountId <= 0))
            throw new InvalidOperationException("Every journal line must have a valid account selected.");

        if (lines.Any(l => l.DebitAmount < 0 || l.CreditAmount < 0))
            throw new InvalidOperationException("Debit and credit amounts cannot be negative.");

        if (lines.Any(l => (l.DebitAmount > 0 && l.CreditAmount > 0) || (l.DebitAmount == 0 && l.CreditAmount == 0)))
            throw new InvalidOperationException("Each journal line must have either a debit or a credit amount (but not both).");

        var totalDebits = lines.Sum(l => l.DebitAmount);
        var totalCredits = lines.Sum(l => l.CreditAmount);

        if (totalDebits != totalCredits)
            throw new InvalidOperationException($"Journal entry is not balanced. Debits: {totalDebits:C}, Credits: {totalCredits:C}.");

        var entryNumber = await GetNextEntryNumberAsync(ct);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsurePeriodOpenAsync(db, entryDate, ct);
        var lineAccountIds = lines.Select(l => l.AccountId).Distinct().ToList();
        var existingAccountIds = await db.Accounts
            .Where(a => lineAccountIds.Contains(a.Id))
            .Select(a => a.Id)
            .ToListAsync(ct);
        var missingAccountIds = lineAccountIds.Except(existingAccountIds).ToList();
        if (missingAccountIds.Count > 0)
            throw new InvalidOperationException("One or more selected accounts are invalid or unavailable for this company.");

        var entry = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = entryDate,
            Description = dto.Description,
            Reference = dto.Reference,
            Status = TransactionStatus.Draft,
            CreatedBy = createdBy,
            Lines = lines.Select(l => new JournalEntryLine
            {
                AccountId = l.AccountId,
                DebitAmount = l.DebitAmount,
                CreditAmount = l.CreditAmount,
                Memo = l.Memo
            }).ToList()
        };

        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);

        return await GetEntryByIdAsync(entry.Id, ct) ?? MapToDto(entry);
    }

    public async Task<JournalEntryDto> PostEntryAsync(int id, string postedBy, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entry = await db.JournalEntries
            .Include(j => j.Lines)
                .ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(j => j.Id == id, ct)
            ?? throw new KeyNotFoundException($"Journal entry with id {id} not found.");

        if (entry.Status != TransactionStatus.Draft)
            throw new InvalidOperationException($"Only Draft entries can be posted. Current status: {entry.Status}.");
        await EnsurePeriodOpenAsync(db, entry.EntryDate, ct);

        entry.Status = TransactionStatus.Posted;
        entry.PostedBy = postedBy;
        entry.PostedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return MapToDto(entry);
    }

    public async Task VoidEntryAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entry = await db.JournalEntries.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Journal entry with id {id} not found.");

        if (entry.Status == TransactionStatus.Voided)
            throw new InvalidOperationException("Entry is already voided.");
        await EnsurePeriodOpenAsync(db, DateTime.UtcNow, ct);

        entry.Status = TransactionStatus.Voided;
        await db.SaveChangesAsync(ct);
    }

    public async Task<string> GetNextEntryNumberAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var lastNumber = await db.JournalEntries
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .OrderByDescending(j => j.EntryNumber)
            .Select(j => j.EntryNumber)
            .FirstOrDefaultAsync(ct);

        if (lastNumber is null)
            return "JE-00001";

        var numericPart = lastNumber["JE-".Length..];
        if (int.TryParse(numericPart, out var number))
            return $"JE-{(number + 1):D5}";

        return "JE-00001";
    }

    private static JournalEntryDto MapToDto(JournalEntry entry) => new()
    {
        Id = entry.Id,
        EntryNumber = entry.EntryNumber,
        EntryDate = entry.EntryDate,
        Description = entry.Description,
        Reference = entry.Reference,
        Status = entry.Status,
        CreatedBy = entry.CreatedBy,
        CreatedAt = entry.CreatedAt,
        TotalDebits = entry.Lines.Sum(l => l.DebitAmount),
        TotalCredits = entry.Lines.Sum(l => l.CreditAmount),
        Lines = entry.Lines.Select(l => new JournalEntryLineDto
        {
            Id = l.Id,
            AccountId = l.AccountId,
            AccountNumber = l.Account?.AccountNumber ?? string.Empty,
            AccountName = l.Account?.Name ?? string.Empty,
            DebitAmount = l.DebitAmount,
            CreditAmount = l.CreditAmount,
            Memo = l.Memo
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
