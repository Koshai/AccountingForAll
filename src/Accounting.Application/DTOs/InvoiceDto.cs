using Accounting.Domain.Enums;

namespace Accounting.Application.DTOs;

public class InvoiceDto
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTime IssueDate { get; set; }
    public DateTime DueDate { get; set; }
    public decimal SubTotal { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal BalanceDue { get; set; }
    public InvoiceStatus Status { get; set; }
    public string StatusName => Status.ToString();
    public string? Notes { get; set; }
    public DateTime? LastEmailAttemptAt { get; set; }
    public DateTime? LastEmailSentAt { get; set; }
    public string? LastEmailRecipient { get; set; }
    public string? LastEmailStatus { get; set; }
    public string? LastEmailError { get; set; }
    public int EmailSendCount { get; set; }
    public List<InvoiceLineDto> Lines { get; set; } = [];
}

public class InvoiceLineDto
{
    public int Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public int? AccountId { get; set; }
    public string? AccountName { get; set; }
}

public class CreateInvoiceDto
{
    public int CustomerId { get; set; }
    public DateTime IssueDate { get; set; } = DateTime.UtcNow;
    public DateTime DueDate { get; set; } = DateTime.UtcNow.AddDays(30);
    public decimal TaxRate { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? Notes { get; set; }
    public string? Terms { get; set; }
    public List<CreateInvoiceLineDto> Lines { get; set; } = [];
}

public class CreateInvoiceLineDto
{
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public int? AccountId { get; set; }
}
