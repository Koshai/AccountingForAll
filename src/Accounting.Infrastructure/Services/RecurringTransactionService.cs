using System.Text.Json;
using System.Collections.Concurrent;
using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Accounting.Infrastructure.Services;

public class RecurringTransactionService : IRecurringTransactionService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> TenantLocks = new();
    private static readonly ConcurrentDictionary<Guid, DateTime> TenantLastRuns = new();
    private static readonly ConcurrentDictionary<Guid, DateTime> TenantLastChecks = new();
    private static readonly ConcurrentDictionary<Guid, int> TenantLastProcessedCounts = new();
    private static readonly TimeSpan TenantCooldown = TimeSpan.FromSeconds(45);
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IJournalEntryService _journalEntryService;
    private readonly ITenantService _tenantService;
    private readonly ILogger<RecurringTransactionService> _logger;

    public RecurringTransactionService(
        IDbContextFactory<AppDbContext> dbFactory,
        IJournalEntryService journalEntryService,
        ITenantService tenantService,
        ILogger<RecurringTransactionService> logger)
    {
        _dbFactory = dbFactory;
        _journalEntryService = journalEntryService;
        _tenantService = tenantService;
        _logger = logger;
    }

    public async Task<List<RecurringTemplateDto>> GetTemplatesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var templates = await db.RecurringTemplates
            .OrderBy(t => t.Status)
            .ThenBy(t => t.NextRunAt)
            .ThenBy(t => t.Name)
            .ToListAsync(ct);

        return templates.Select(MapToDto).ToList();
    }

    public async Task<RecurringTemplateDto> CreateJournalTemplateAsync(CreateRecurringTemplateDto dto, string createdBy, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Template name is required.");
        if (dto.JournalTemplate.Lines.Count < 2)
            throw new InvalidOperationException("A recurring journal template must have at least two lines.");

        if (dto.JournalTemplate.Lines.Any(l => l.AccountId <= 0))
            throw new InvalidOperationException("Each recurring line must have a valid account selected.");
        if (dto.JournalTemplate.Lines.Any(l => l.DebitAmount < 0 || l.CreditAmount < 0))
            throw new InvalidOperationException("Recurring line amounts cannot be negative.");
        if (dto.JournalTemplate.Lines.Any(l => (l.DebitAmount > 0 && l.CreditAmount > 0) || (l.DebitAmount == 0 && l.CreditAmount == 0)))
            throw new InvalidOperationException("Each recurring line must contain either debit or credit amount (but not both).");

        var totalDebits = dto.JournalTemplate.Lines.Sum(l => l.DebitAmount);
        var totalCredits = dto.JournalTemplate.Lines.Sum(l => l.CreditAmount);
        if (totalDebits != totalCredits)
            throw new InvalidOperationException($"Recurring template is not balanced. Debits: {totalDebits:C}, Credits: {totalCredits:C}.");

        var startDate = EnsureUtc(dto.StartDate).Date;
        DateTime? endDate = dto.EndDate.HasValue ? EnsureUtc(dto.EndDate.Value).Date : null;
        if (endDate.HasValue && endDate.Value < startDate)
            throw new InvalidOperationException("End date must be after start date.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var requestedAccountIds = dto.JournalTemplate.Lines.Select(l => l.AccountId).Distinct().ToList();
        var existingAccountIds = await db.Accounts
            .Where(a => requestedAccountIds.Contains(a.Id))
            .Select(a => a.Id)
            .ToListAsync(ct);
        if (requestedAccountIds.Except(existingAccountIds).Any())
            throw new InvalidOperationException("One or more recurring template accounts are invalid for this company.");

        var payload = JsonSerializer.Serialize(dto.JournalTemplate, JsonOptions);

        var template = new RecurringTemplate
        {
            Name = dto.Name.Trim(),
            TransactionType = RecurringTransactionType.JournalEntry,
            Frequency = dto.Frequency,
            Status = RecurringStatus.Active,
            StartDate = startDate,
            NextRunAt = startDate,
            EndDate = endDate,
            AutoPost = dto.AutoPost,
            PayloadJson = payload,
            CreatedBy = createdBy
        };

        db.RecurringTemplates.Add(template);
        await db.SaveChangesAsync(ct);

        return MapToDto(template);
    }

    public async Task PauseAsync(int templateId, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var template = await db.RecurringTemplates.FirstOrDefaultAsync(t => t.Id == templateId, ct)
            ?? throw new KeyNotFoundException($"Recurring template with id {templateId} not found.");

        if (template.Status == RecurringStatus.Completed)
            throw new InvalidOperationException("Completed templates cannot be paused.");

        template.Status = RecurringStatus.Paused;
        await db.SaveChangesAsync(ct);
    }

    public async Task ResumeAsync(int templateId, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var template = await db.RecurringTemplates.FirstOrDefaultAsync(t => t.Id == templateId, ct)
            ?? throw new KeyNotFoundException($"Recurring template with id {templateId} not found.");

        if (template.Status == RecurringStatus.Completed)
            throw new InvalidOperationException("Completed templates cannot be resumed.");

        template.Status = RecurringStatus.Active;
        if (template.NextRunAt < DateTime.UtcNow.Date)
            template.NextRunAt = DateTime.UtcNow.Date;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int templateId, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var template = await db.RecurringTemplates.FirstOrDefaultAsync(t => t.Id == templateId, ct)
            ?? throw new KeyNotFoundException($"Recurring template with id {templateId} not found.");

        db.RecurringTemplates.Remove(template);
        await db.SaveChangesAsync(ct);
    }

    public async Task RunNowAsync(int templateId, string executedBy, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await ExecuteAsync(templateId, executedBy, forceRun: true, ct);
    }

    public async Task ProcessDueTemplateAsync(int templateId, CancellationToken ct = default)
    {
        await ExecuteAsync(templateId, "Recurring Scheduler", forceRun: false, ct);
    }

    public async Task<int> TriggerDueForCurrentTenantAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantService.GetCurrentTenantId();
        if (tenantId == Guid.Empty)
            return 0;

        var now = DateTime.UtcNow;
        if (TenantLastRuns.TryGetValue(tenantId, out var lastRun) && now - lastRun < TenantCooldown)
            return 0;

        var tenantLock = TenantLocks.GetOrAdd(tenantId, _ => new SemaphoreSlim(1, 1));
        if (!await tenantLock.WaitAsync(0, ct))
            return 0;

        try
        {
            now = DateTime.UtcNow;
            if (TenantLastRuns.TryGetValue(tenantId, out lastRun) && now - lastRun < TenantCooldown)
                return 0;

            TenantLastRuns[tenantId] = now;
            TenantLastChecks[tenantId] = now;

            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            var dueTemplateIds = await db.RecurringTemplates
                .Where(t => t.Status == RecurringStatus.Active && t.NextRunAt <= DateTime.UtcNow)
                .OrderBy(t => t.NextRunAt)
                .Select(t => t.Id)
                .Take(20)
                .ToListAsync(ct);

            var processed = 0;
            foreach (var templateId in dueTemplateIds)
            {
                try
                {
                    await ExecuteAsync(templateId, "Recurring Auto Runner", forceRun: false, ct);
                    processed += 1;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Recurring auto runner failed for template id {TemplateId}",
                        templateId);
                }
            }

            TenantLastProcessedCounts[tenantId] = processed;
            return processed;
        }
        finally
        {
            tenantLock.Release();
        }
    }

    public Task<RecurringRunnerStatusDto> GetRunnerStatusForCurrentTenantAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantService.GetCurrentTenantId();
        if (tenantId == Guid.Empty)
            return Task.FromResult(new RecurringRunnerStatusDto());

        TenantLastChecks.TryGetValue(tenantId, out var lastCheckedAt);
        TenantLastProcessedCounts.TryGetValue(tenantId, out var processedCount);

        return Task.FromResult(new RecurringRunnerStatusDto
        {
            LastCheckedAt = lastCheckedAt == default ? null : lastCheckedAt,
            LastProcessedCount = processedCount
        });
    }

    private async Task ExecuteAsync(int templateId, string executedBy, bool forceRun, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var template = await db.RecurringTemplates.FirstOrDefaultAsync(t => t.Id == templateId, ct)
            ?? throw new KeyNotFoundException($"Recurring template with id {templateId} not found.");

        if (template.Status == RecurringStatus.Completed)
            throw new InvalidOperationException("This recurring template is completed.");

        if (!forceRun && template.Status != RecurringStatus.Active)
            return;

        if (!forceRun && template.NextRunAt > DateTime.UtcNow)
            return;

        if (template.EndDate.HasValue && template.NextRunAt.Date > template.EndDate.Value.Date)
        {
            template.Status = RecurringStatus.Completed;
            await db.SaveChangesAsync(ct);
            return;
        }

        template.LastRunAt = DateTime.UtcNow;

        try
        {
            var journalPayload = JsonSerializer.Deserialize<RecurringJournalTemplateDto>(template.PayloadJson, JsonOptions)
                ?? throw new InvalidOperationException("Recurring template payload is invalid.");

            var entryDate = forceRun ? DateTime.UtcNow.Date : template.NextRunAt.Date;
            var entry = await _journalEntryService.CreateEntryAsync(new CreateJournalEntryDto
            {
                EntryDate = entryDate,
                Description = journalPayload.Description,
                Reference = journalPayload.Reference,
                Lines = journalPayload.Lines.Select(l => new CreateJournalEntryLineDto
                {
                    AccountId = l.AccountId,
                    DebitAmount = l.DebitAmount,
                    CreditAmount = l.CreditAmount,
                    Memo = l.Memo
                }).ToList()
            }, executedBy, ct);

            if (template.AutoPost)
                await _journalEntryService.PostEntryAsync(entry.Id, executedBy, ct);

            template.RunCount += 1;
            template.LastSuccessAt = DateTime.UtcNow;
            template.LastError = null;

            if (template.Status == RecurringStatus.Active)
            {
                var nextRun = GetNextOccurrence(template.NextRunAt, template.Frequency);
                if (template.EndDate.HasValue && nextRun.Date > template.EndDate.Value.Date)
                    template.Status = RecurringStatus.Completed;
                else
                    template.NextRunAt = nextRun;
            }

            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            template.LastError = TruncateError(ex.Message);
            await db.SaveChangesAsync(ct);
            throw;
        }
    }

    private static DateTime GetNextOccurrence(DateTime from, RecurringFrequency frequency) => frequency switch
    {
        RecurringFrequency.Weekly => from.AddDays(7),
        RecurringFrequency.Monthly => from.AddMonths(1),
        RecurringFrequency.Quarterly => from.AddMonths(3),
        RecurringFrequency.Yearly => from.AddYears(1),
        _ => from.AddMonths(1)
    };

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static string TruncateError(string message)
    {
        const int maxLength = 1000;
        return message.Length <= maxLength ? message : message[..maxLength];
    }

    private static RecurringTemplateDto MapToDto(RecurringTemplate template)
    {
        var journalTemplate = JsonSerializer.Deserialize<RecurringJournalTemplateDto>(template.PayloadJson, JsonOptions)
            ?? new RecurringJournalTemplateDto();

        return new RecurringTemplateDto
        {
            Id = template.Id,
            Name = template.Name,
            TransactionType = template.TransactionType,
            Frequency = template.Frequency,
            Status = template.Status,
            StartDate = template.StartDate,
            NextRunAt = template.NextRunAt,
            EndDate = template.EndDate,
            AutoPost = template.AutoPost,
            LastRunAt = template.LastRunAt,
            LastSuccessAt = template.LastSuccessAt,
            LastError = template.LastError,
            RunCount = template.RunCount,
            CreatedBy = template.CreatedBy,
            JournalTemplate = journalTemplate
        };
    }
}
