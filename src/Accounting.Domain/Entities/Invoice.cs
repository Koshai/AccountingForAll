using Accounting.Domain.Common;
using Accounting.Domain.Enums;

namespace Accounting.Domain.Entities;

/// <summary>
/// An invoice is a formal request for payment sent to a customer.
/// When created, it increases Accounts Receivable (what customers owe you).
/// </summary>
public class Invoice : TenantEntity
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public DateTime IssueDate { get; set; }
    public DateTime DueDate { get; set; }

    public decimal SubTotal { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public string? Notes { get; set; }
    public string? Terms { get; set; }
    public DateTime? LastEmailAttemptAt { get; set; }
    public DateTime? LastEmailSentAt { get; set; }
    public string? LastEmailRecipient { get; set; }
    public string? LastEmailStatus { get; set; }
    public string? LastEmailError { get; set; }
    public int EmailSendCount { get; set; }

    public ICollection<InvoiceLine> Lines { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];
    public JournalEntry? JournalEntry { get; set; }

    public decimal BalanceDue => TotalAmount - AmountPaid;
    public bool IsOverdue => DueDate < DateTime.UtcNow && Status != InvoiceStatus.Paid && Status != InvoiceStatus.Voided;
}
