using Accounting.Domain.Common;
using Accounting.Domain.Enums;

namespace Accounting.Domain.Entities;

/// <summary>
/// A bill represents money you owe to a vendor.
/// When recorded, it increases Accounts Payable (what you owe others).
/// </summary>
public class Bill : TenantEntity
{
    public string BillNumber { get; set; } = string.Empty;
    public int VendorId { get; set; }
    public Vendor Vendor { get; set; } = null!;

    public DateTime BillDate { get; set; }
    public DateTime DueDate { get; set; }

    public decimal SubTotal { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }

    public BillStatus Status { get; set; } = BillStatus.Draft;
    public string? Notes { get; set; }
    public string? ReferenceNumber { get; set; }

    public ICollection<BillLine> Lines { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];
    public JournalEntry? JournalEntry { get; set; }

    public decimal BalanceDue => TotalAmount - AmountPaid;
    public bool IsOverdue => DueDate < DateTime.UtcNow && Status != BillStatus.Paid && Status != BillStatus.Voided;
}
