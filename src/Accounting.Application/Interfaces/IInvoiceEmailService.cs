namespace Accounting.Application.Interfaces;

public interface IInvoiceEmailService
{
    Task SendInvoiceEmailAsync(int invoiceId, string? recipientEmail = null, CancellationToken ct = default);
}
