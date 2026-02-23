using Accounting.Domain.Common;

namespace Accounting.Domain.Entities;

/// <summary>
/// Represents a fiscal period (usually a month) within a fiscal year.
/// Periods can be closed to prevent further modifications to that timeframe.
/// </summary>
public class FiscalPeriod : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int FiscalYear { get; set; }
    public int PeriodNumber { get; set; }
    public bool IsClosed { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedBy { get; set; }
}
