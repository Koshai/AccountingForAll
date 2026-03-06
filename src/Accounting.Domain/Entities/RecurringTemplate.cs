using Accounting.Domain.Common;
using Accounting.Domain.Enums;

namespace Accounting.Domain.Entities;

public class RecurringTemplate : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public RecurringTransactionType TransactionType { get; set; } = RecurringTransactionType.JournalEntry;
    public RecurringFrequency Frequency { get; set; } = RecurringFrequency.Monthly;
    public RecurringStatus Status { get; set; } = RecurringStatus.Active;
    public DateTime StartDate { get; set; }
    public DateTime NextRunAt { get; set; }
    public DateTime? EndDate { get; set; }
    public bool AutoPost { get; set; } = true;
    public string PayloadJson { get; set; } = string.Empty;
    public DateTime? LastRunAt { get; set; }
    public DateTime? LastSuccessAt { get; set; }
    public string? LastError { get; set; }
    public int RunCount { get; set; }
    public string? CreatedBy { get; set; }
}
