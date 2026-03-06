using Accounting.Domain.Enums;

namespace Accounting.Application.DTOs;

public class RecurringTemplateDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public RecurringTransactionType TransactionType { get; set; }
    public RecurringFrequency Frequency { get; set; }
    public RecurringStatus Status { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime NextRunAt { get; set; }
    public DateTime? EndDate { get; set; }
    public bool AutoPost { get; set; }
    public DateTime? LastRunAt { get; set; }
    public DateTime? LastSuccessAt { get; set; }
    public string? LastError { get; set; }
    public int RunCount { get; set; }
    public string? CreatedBy { get; set; }
    public RecurringJournalTemplateDto JournalTemplate { get; set; } = new();
}

public class CreateRecurringTemplateDto
{
    public string Name { get; set; } = string.Empty;
    public RecurringFrequency Frequency { get; set; } = RecurringFrequency.Monthly;
    public DateTime StartDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime? EndDate { get; set; }
    public bool AutoPost { get; set; } = true;
    public RecurringJournalTemplateDto JournalTemplate { get; set; } = new();
}

public class RecurringJournalTemplateDto
{
    public string? Description { get; set; }
    public string? Reference { get; set; }
    public List<RecurringJournalTemplateLineDto> Lines { get; set; } = [];
}

public class RecurringJournalTemplateLineDto
{
    public int AccountId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Memo { get; set; }
}

public class RecurringRunnerStatusDto
{
    public DateTime? LastCheckedAt { get; set; }
    public int LastProcessedCount { get; set; }
}
