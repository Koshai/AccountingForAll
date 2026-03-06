using Accounting.Domain.Common;

namespace Accounting.Domain.Entities;

public class Budget : TenantEntity
{
    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
}
