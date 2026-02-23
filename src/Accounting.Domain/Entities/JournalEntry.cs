using Accounting.Domain.Common;
using Accounting.Domain.Enums;

namespace Accounting.Domain.Entities;

/// <summary>
/// A journal entry is the fundamental record in double-entry bookkeeping.
/// Every transaction must have at least two lines where total debits = total credits.
/// </summary>
public class JournalEntry : TenantEntity
{
    public string EntryNumber { get; set; } = string.Empty;
    public DateTime EntryDate { get; set; }
    public string? Description { get; set; }
    public string? Reference { get; set; }
    public TransactionStatus Status { get; set; } = TransactionStatus.Draft;
    public string? CreatedBy { get; set; }
    public string? PostedBy { get; set; }
    public DateTime? PostedAt { get; set; }

    /// <summary>
    /// Optional link back to the source document (invoice or bill) that auto-generated this entry.
    /// </summary>
    public int? SourceInvoiceId { get; set; }
    public Invoice? SourceInvoice { get; set; }
    public int? SourceBillId { get; set; }
    public Bill? SourceBill { get; set; }

    public ICollection<JournalEntryLine> Lines { get; set; } = [];

    public decimal TotalDebits => Lines.Sum(l => l.DebitAmount);
    public decimal TotalCredits => Lines.Sum(l => l.CreditAmount);
    public bool IsBalanced => TotalDebits == TotalCredits;
}
