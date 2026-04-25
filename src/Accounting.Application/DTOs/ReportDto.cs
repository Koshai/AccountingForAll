namespace Accounting.Application.DTOs;

public class FinancialReportDto
{
    public string ReportName { get; set; } = string.Empty;
    public DateTime AsOfDate { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<ReportSectionDto> Sections { get; set; } = [];
    public decimal GrandTotal { get; set; }
}

public class ReportSectionDto
{
    public string Title { get; set; } = string.Empty;
    public List<ReportLineDto> Lines { get; set; } = [];
    public decimal SectionTotal { get; set; }
}

public class ReportLineDto
{
    public string AccountNumber { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public int Depth { get; set; }
}

public class GeneralLedgerDto
{
    public int AccountId { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public decimal OpeningBalance { get; set; }
    public decimal ClosingBalance { get; set; }
    public List<LedgerTransactionDto> Transactions { get; set; } = [];
}

public class LedgerTransactionDto
{
    public DateTime Date { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningBalance { get; set; }
}

public class TaxReportDto
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal TaxableSales { get; set; }
    public decimal SalesTaxCollected { get; set; }
    public decimal TaxablePurchases { get; set; }
    public decimal PurchaseTaxPaid { get; set; }
    public decimal NetTaxPayable => SalesTaxCollected - PurchaseTaxPaid;
    public List<TaxReportMonthDto> MonthlyBreakdown { get; set; } = [];
}

public class TaxReportMonthDto
{
    public string Month { get; set; } = string.Empty;
    public decimal TaxableSales { get; set; }
    public decimal SalesTaxCollected { get; set; }
    public decimal TaxablePurchases { get; set; }
    public decimal PurchaseTaxPaid { get; set; }
    public decimal NetTaxPayable => SalesTaxCollected - PurchaseTaxPaid;
}

public class TrialBalanceDto
{
    public DateTime AsOfDate { get; set; }
    public List<TrialBalanceLineDto> Lines { get; set; } = [];
    public decimal TotalDebits { get; set; }
    public decimal TotalCredits { get; set; }
    public bool IsBalanced => TotalDebits == TotalCredits;
}

public class TrialBalanceLineDto
{
    public string AccountNumber { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
}

public class AgingReportDto
{
    public DateTime AsOfDate { get; set; }
    public List<AgingLineDto> Lines { get; set; } = [];
    public decimal Current { get; set; }
    public decimal Days1To30 { get; set; }
    public decimal Days31To60 { get; set; }
    public decimal Days61To90 { get; set; }
    public decimal DaysOver90 { get; set; }
    public decimal Total => Current + Days1To30 + Days31To60 + Days61To90 + DaysOver90;
}

public class AgingLineDto
{
    public string Name { get; set; } = string.Empty;
    public decimal Current { get; set; }
    public decimal Days1To30 { get; set; }
    public decimal Days31To60 { get; set; }
    public decimal Days61To90 { get; set; }
    public decimal DaysOver90 { get; set; }
    public decimal Total => Current + Days1To30 + Days31To60 + Days61To90 + DaysOver90;
}
