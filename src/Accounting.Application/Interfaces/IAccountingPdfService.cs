using Accounting.Application.DTOs;

namespace Accounting.Application.Interfaces;

public interface IAccountingPdfService
{
    Task<InvoicePdfResultDto> GenerateProfitLossPdfAsync(DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default);
    Task<InvoicePdfResultDto> GenerateBalanceSheetPdfAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default);
    Task<InvoicePdfResultDto> GenerateGeneralLedgerPdfAsync(int accountId, DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default);
    Task<InvoicePdfResultDto> GenerateTrialBalancePdfAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default);
    Task<InvoicePdfResultDto> GenerateAccountsReceivableAgingPdfAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default);
    Task<InvoicePdfResultDto> GenerateAccountsPayableAgingPdfAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default);
    Task<InvoicePdfResultDto> GenerateBillPdfAsync(int billId, CancellationToken ct = default);
    Task<InvoicePdfResultDto> GenerateJournalEntryPdfAsync(int entryId, CancellationToken ct = default);
    Task<InvoicePdfResultDto> GenerateCustomerStatementPdfAsync(int customerId, DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default);
}
