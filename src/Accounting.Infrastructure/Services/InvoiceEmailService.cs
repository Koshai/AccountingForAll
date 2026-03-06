using System.Net;
using System.Net.Mail;
using Accounting.Application.Interfaces;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Accounting.Infrastructure.Services;

public class InvoiceEmailService : IInvoiceEmailService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IInvoicePdfService _invoicePdfService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<InvoiceEmailService> _logger;

    public InvoiceEmailService(
        IDbContextFactory<AppDbContext> dbFactory,
        IInvoicePdfService invoicePdfService,
        IConfiguration configuration,
        ILogger<InvoiceEmailService> logger)
    {
        _dbFactory = dbFactory;
        _invoicePdfService = invoicePdfService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendInvoiceEmailAsync(int invoiceId, string? recipientEmail = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var invoice = await db.Invoices
            .Include(i => i.Customer)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, ct)
            ?? throw new KeyNotFoundException($"Invoice with id {invoiceId} not found.");

        var tenant = await db.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == invoice.TenantId, ct)
            ?? throw new KeyNotFoundException("Tenant not found for the invoice.");

        var toEmail = string.IsNullOrWhiteSpace(recipientEmail) ? invoice.Customer.Email : recipientEmail;
        var attemptTime = DateTime.UtcNow;
        invoice.LastEmailAttemptAt = attemptTime;
        invoice.LastEmailRecipient = toEmail;

        try
        {
            if (string.IsNullOrWhiteSpace(toEmail))
                throw new InvalidOperationException("Customer email is missing. Add a customer email before sending.");

            var host = _configuration["Email:Smtp:Host"];
            if (string.IsNullOrWhiteSpace(host))
                throw new InvalidOperationException("Email SMTP host is not configured.");

            var port = int.TryParse(_configuration["Email:Smtp:Port"], out var parsedPort) ? parsedPort : 587;
            var username = _configuration["Email:Smtp:Username"];
            var password = _configuration["Email:Smtp:Password"];
            var enableSsl = !bool.TryParse(_configuration["Email:Smtp:EnableSsl"], out var parsedSsl) || parsedSsl;

            var fromAddress = _configuration["Email:FromAddress"];
            if (string.IsNullOrWhiteSpace(fromAddress))
                fromAddress = username;
            if (string.IsNullOrWhiteSpace(fromAddress))
                throw new InvalidOperationException("Email sender address is not configured.");

            var fromName = _configuration["Email:FromName"] ?? tenant.CompanyName;
            var appName = _configuration["Pdf:AppName"] ?? "LedgerLite";

            var pdf = await _invoicePdfService.GenerateInvoicePdfAsync(invoiceId, ct);

            using var message = new MailMessage
            {
                From = new MailAddress(fromAddress, fromName),
                Subject = $"{tenant.CompanyName} invoice {invoice.InvoiceNumber}",
                Body =
                    $"Hello {invoice.Customer.Name},\n\n" +
                    $"Please find attached your invoice {invoice.InvoiceNumber} for {invoice.TotalAmount:C}.\n" +
                    $"Due date: {invoice.DueDate:MMMM d, yyyy}\n\n" +
                    $"Thank you,\n{tenant.CompanyName}\n\nSent via {appName}",
                IsBodyHtml = false
            };
            message.To.Add(toEmail);

            await using var pdfStream = new MemoryStream(pdf.Content);
            var attachment = new Attachment(pdfStream, pdf.FileName, pdf.ContentType);
            message.Attachments.Add(attachment);

            using var smtp = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl
            };

            if (!string.IsNullOrWhiteSpace(username))
                smtp.Credentials = new NetworkCredential(username, password);

            await smtp.SendMailAsync(message);

            invoice.LastEmailStatus = "Sent";
            invoice.LastEmailSentAt = DateTime.UtcNow;
            invoice.LastEmailError = null;
            invoice.EmailSendCount += 1;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            invoice.LastEmailStatus = "Failed";
            invoice.LastEmailError = TruncateError(ex.Message);
            await db.SaveChangesAsync(ct);

            _logger.LogError(ex, "Failed to send invoice email for invoice id {InvoiceId}", invoiceId);
            throw new InvalidOperationException("Failed to send invoice email. Check SMTP settings and try again.");
        }
    }

    private static string TruncateError(string errorMessage)
    {
        const int maxLength = 1000;
        if (errorMessage.Length <= maxLength)
            return errorMessage;

        return errorMessage[..maxLength];
    }
}
