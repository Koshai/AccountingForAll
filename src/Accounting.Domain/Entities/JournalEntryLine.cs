using Accounting.Domain.Common;

namespace Accounting.Domain.Entities;

/// <summary>
/// A single debit or credit line within a journal entry.
/// Each line affects exactly one account. A line has either a debit or a credit amount (not both).
/// </summary>
public class JournalEntryLine : BaseEntity
{
    public int JournalEntryId { get; set; }
    public JournalEntry JournalEntry { get; set; } = null!;

    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Memo { get; set; }
}
