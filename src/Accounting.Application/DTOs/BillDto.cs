using Accounting.Domain.Enums;

namespace Accounting.Application.DTOs;

public class BillDto
{
    public int Id { get; set; }
    public string BillNumber { get; set; } = string.Empty;
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public DateTime BillDate { get; set; }
    public DateTime DueDate { get; set; }
    public decimal SubTotal { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public BillStatus Status { get; set; }
    public string StatusName => Status.ToString();
    public string? Notes { get; set; }
    public List<BillLineDto> Lines { get; set; } = [];
}

public class BillLineDto
{
    public int Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public int? AccountId { get; set; }
    public string? AccountName { get; set; }
}

public class CreateBillDto
{
    public int VendorId { get; set; }
    public DateTime BillDate { get; set; } = DateTime.UtcNow;
    public DateTime DueDate { get; set; } = DateTime.UtcNow.AddDays(30);
    public decimal TaxRate { get; set; }
    public string? Notes { get; set; }
    public string? ReferenceNumber { get; set; }
    public List<CreateBillLineDto> Lines { get; set; } = [];
}

public class CreateBillLineDto
{
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public int? AccountId { get; set; }
}
