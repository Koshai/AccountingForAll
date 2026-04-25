using Accounting.Application.DTOs;
using Accounting.Domain.Enums;

namespace Accounting.Application.Interfaces;

public interface IInvoiceService
{
    Task<List<InvoiceDto>> GetAllInvoicesAsync(InvoiceStatus? status = null, CancellationToken ct = default);
    Task<InvoiceDto?> GetInvoiceByIdAsync(int id, CancellationToken ct = default);
    Task<InvoiceDto> CreateInvoiceAsync(CreateInvoiceDto dto, CancellationToken ct = default);
    Task<InvoiceDto> SendInvoiceAsync(int id, CancellationToken ct = default);
    Task RecordPaymentAsync(int invoiceId, decimal amount, PaymentMethod method, DateTime paymentDate, int? depositAccountId = null, CancellationToken ct = default);
    Task VoidInvoiceAsync(int id, CancellationToken ct = default);
    Task<string> GetNextInvoiceNumberAsync(CancellationToken ct = default);
}
