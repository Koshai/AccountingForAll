namespace Accounting.Application.DTOs;

public class DashboardDto
{
    public decimal TotalCash { get; set; }
    public decimal TotalReceivables { get; set; }
    public decimal TotalPayables { get; set; }
    public decimal NetIncome { get; set; }
    public int OverdueInvoiceCount { get; set; }
    public int OverdueBillCount { get; set; }
    public List<RecentTransactionDto> RecentTransactions { get; set; } = [];
    public List<MonthlyRevenueExpenseDto> MonthlyTrend { get; set; } = [];
}

public class RecentTransactionDto
{
    public DateTime Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Type { get; set; } = string.Empty;
}

public class MonthlyRevenueExpenseDto
{
    public string Month { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public decimal Expenses { get; set; }
}
