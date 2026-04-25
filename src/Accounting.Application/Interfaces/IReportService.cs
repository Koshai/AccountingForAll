using Accounting.Application.DTOs;

namespace Accounting.Application.Interfaces;

public interface IReportService
{
    Task<FinancialReportDto> GetProfitAndLossAsync(DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default);
    Task<FinancialReportDto> GetBalanceSheetAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default);
    Task<GeneralLedgerDto> GetGeneralLedgerAsync(int accountId, DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default);
    Task<TaxReportDto> GetTaxReportAsync(DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default);
    Task<TrialBalanceDto> GetTrialBalanceAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default);
    Task<AgingReportDto> GetAccountsReceivableAgingAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default);
    Task<AgingReportDto> GetAccountsPayableAgingAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default);
    Task<DashboardDto> GetDashboardAsync(bool includeSampleData = false, CancellationToken ct = default);
}
