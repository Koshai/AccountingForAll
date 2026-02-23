using Accounting.Domain.Common;
using Accounting.Domain.Enums;

namespace Accounting.Domain.Entities;

/// <summary>
/// Records actual money movement -- either receiving payment from a customer (for an invoice)
/// or making payment to a vendor (for a bill).
/// </summary>
public class Payment : TenantEntity
{
    public string PaymentNumber { get; set; } = string.Empty;
    public DateTime PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }

    public int? InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }

    public int? BillId { get; set; }
    public Bill? Bill { get; set; }

    public int? DepositAccountId { get; set; }
    public Account? DepositAccount { get; set; }
}
