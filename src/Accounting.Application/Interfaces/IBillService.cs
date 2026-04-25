using Accounting.Application.DTOs;
using Accounting.Domain.Enums;

namespace Accounting.Application.Interfaces;

public interface IBillService
{
    Task<List<BillDto>> GetAllBillsAsync(BillStatus? status = null, CancellationToken ct = default);
    Task<BillDto?> GetBillByIdAsync(int id, CancellationToken ct = default);
    Task<BillDto> CreateBillAsync(CreateBillDto dto, CancellationToken ct = default);
    Task<BillDto> ReceiveBillAsync(int id, CancellationToken ct = default);
    Task RecordPaymentAsync(int billId, decimal amount, PaymentMethod method, DateTime paymentDate, int? depositAccountId = null, CancellationToken ct = default);
    Task VoidBillAsync(int id, CancellationToken ct = default);
}
