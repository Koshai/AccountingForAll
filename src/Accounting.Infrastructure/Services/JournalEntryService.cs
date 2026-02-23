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

    public JournalEntryService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<List<JournalEntryDto>> GetAllEntriesAsync(DateTime? from = null, DateTime? to = null, CancellationToken ct = default)
    {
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
        if (dto.Lines.Count < 2)
            throw new InvalidOperationException("A journal entry must have at least two lines.");

        var totalDebits = dto.Lines.Sum(l => l.DebitAmount);
        var totalCredits = dto.Lines.Sum(l => l.CreditAmount);

        if (totalDebits != totalCredits)
            throw new InvalidOperationException($"Journal entry is not balanced. Debits: {totalDebits:C}, Credits: {totalCredits:C}.");

        var entryNumber = await GetNextEntryNumberAsync(ct);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entry = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = dto.EntryDate,
            Description = dto.Description,
            Reference = dto.Reference,
            Status = TransactionStatus.Draft,
            CreatedBy = createdBy,
            Lines = dto.Lines.Select(l => new JournalEntryLine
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
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entry = await db.JournalEntries
            .Include(j => j.Lines)
                .ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(j => j.Id == id, ct)
            ?? throw new KeyNotFoundException($"Journal entry with id {id} not found.");

        if (entry.Status != TransactionStatus.Draft)
            throw new InvalidOperationException($"Only Draft entries can be posted. Current status: {entry.Status}.");

        entry.Status = TransactionStatus.Posted;
        entry.PostedBy = postedBy;
        entry.PostedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return MapToDto(entry);
    }

    public async Task VoidEntryAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entry = await db.JournalEntries.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Journal entry with id {id} not found.");

        if (entry.Status == TransactionStatus.Voided)
            throw new InvalidOperationException("Entry is already voided.");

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
}
