using Accounting.Application.DTOs;

namespace Accounting.Application.Interfaces;

public interface IInvoicePdfService
{
    Task<InvoicePdfResultDto> GenerateInvoicePdfAsync(int invoiceId, CancellationToken ct = default);
}
