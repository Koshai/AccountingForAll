using Accounting.Domain.Common;

namespace Accounting.Domain.Entities;

public class InvoiceLine : BaseEntity
{
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;

    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }

    public int? AccountId { get; set; }
    public Account? Account { get; set; }
}
