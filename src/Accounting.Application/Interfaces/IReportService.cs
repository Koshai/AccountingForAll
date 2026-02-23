using Accounting.Application.DTOs;

namespace Accounting.Application.Interfaces;

public interface IReportService
{
    Task<FinancialReportDto> GetProfitAndLossAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<FinancialReportDto> GetBalanceSheetAsync(DateTime asOfDate, CancellationToken ct = default);
    Task<GeneralLedgerDto> GetGeneralLedgerAsync(int accountId, DateTime from, DateTime to, CancellationToken ct = default);
    Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default);
}
