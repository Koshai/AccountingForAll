using System.Globalization;
using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Accounting.Infrastructure.Services;

public class InvoicePdfService : IInvoicePdfService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IConfiguration _configuration;

    public InvoicePdfService(IDbContextFactory<AppDbContext> dbFactory, IConfiguration configuration)
    {
        _dbFactory = dbFactory;
        _configuration = configuration;
    }

    public async Task<InvoicePdfResultDto> GenerateInvoicePdfAsync(int invoiceId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var invoice = await db.Invoices
            .AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.Lines)
                .ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, ct)
            ?? throw new KeyNotFoundException($"Invoice with id {invoiceId} not found.");

        var tenant = await db.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == invoice.TenantId, ct)
            ?? throw new KeyNotFoundException("Tenant was not found for this invoice.");

        var model = BuildModel(invoice, tenant);
        var appName = _configuration["Pdf:AppName"] ?? "LedgerLite";
        var footerText = _configuration["Pdf:FooterText"] ?? "Thank you for your business.";

        var content = Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(e => ComposeHeader(e, model, appName));
                page.Content().PaddingVertical(14).Element(e => ComposeContent(e, model));
                page.Footer().AlignCenter().Text($"{footerText} | Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC").FontSize(9).FontColor(Colors.Grey.Darken1);
            });
        }).GeneratePdf();

        return new InvoicePdfResultDto
        {
            FileName = $"invoice-{model.InvoiceNumber}.pdf",
            Content = content,
            ContentType = "application/pdf"
        };
    }

    private static InvoicePdfDto BuildModel(Invoice invoice, Tenant tenant)
    {
        return new InvoicePdfDto
        {
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            Status = invoice.Status,
            IssueDate = invoice.IssueDate,
            DueDate = invoice.DueDate,
            CurrencyCode = string.IsNullOrWhiteSpace(tenant.Currency) ? "USD" : tenant.Currency,
            SubTotal = invoice.SubTotal,
            TaxRate = invoice.TaxRate,
            TaxAmount = invoice.TaxAmount,
            DiscountAmount = invoice.DiscountAmount,
            TotalAmount = invoice.TotalAmount,
            AmountPaid = invoice.AmountPaid,
            BalanceDue = invoice.BalanceDue,
            Notes = invoice.Notes,
            Terms = invoice.Terms,
            CompanyName = tenant.CompanyName,
            CompanyAddress = tenant.Address,
            CompanyPhone = tenant.Phone,
            CompanyEmail = tenant.Email,
            CompanyTaxId = tenant.TaxId,
            CustomerName = invoice.Customer.Name,
            CustomerEmail = invoice.Customer.Email,
            CustomerPhone = invoice.Customer.Phone,
            CustomerAddress = invoice.Customer.Address,
            CustomerCity = invoice.Customer.City,
            CustomerState = invoice.Customer.State,
            CustomerZipCode = invoice.Customer.ZipCode,
            CustomerCountry = invoice.Customer.Country,
            Lines = invoice.Lines.Select(l => new InvoicePdfLineDto
            {
                Description = l.Description,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                Amount = l.Amount,
                AccountName = l.Account?.Name
            }).ToList()
        };
    }

    private static void ComposeHeader(IContainer container, InvoicePdfDto model, string appName)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text(model.CompanyName).FontSize(18).SemiBold();
                column.Item().Text(string.IsNullOrWhiteSpace(model.CompanyAddress) ? appName : model.CompanyAddress).FontColor(Colors.Grey.Darken2);
                if (!string.IsNullOrWhiteSpace(model.CompanyEmail))
                    column.Item().Text(model.CompanyEmail).FontColor(Colors.Grey.Darken2);
                if (!string.IsNullOrWhiteSpace(model.CompanyPhone))
                    column.Item().Text(model.CompanyPhone).FontColor(Colors.Grey.Darken2);
            });

            row.ConstantItem(210).AlignRight().Column(column =>
            {
                column.Item().Text("INVOICE").FontSize(24).SemiBold().FontColor(Colors.Blue.Darken2);
                column.Item().PaddingTop(6).Text($"Invoice #: {model.InvoiceNumber}");
                column.Item().Text($"Issue Date: {model.IssueDate:MMM d, yyyy}");
                column.Item().Text($"Due Date: {model.DueDate:MMM d, yyyy}");
                column.Item().Text($"Status: {model.Status}");
            });
        });
    }

    private static void ComposeContent(IContainer container, InvoicePdfDto model)
    {
        container.Column(column =>
        {
            column.Spacing(12);

            column.Item().Row(row =>
            {
                row.RelativeItem().Padding(10).Border(1).BorderColor(Colors.Grey.Lighten2).Column(c =>
                {
                    c.Item().Text("Bill To").SemiBold();
                    c.Item().Text(model.CustomerName);
                    c.Item().Text(JoinAddress(model));
                    if (!string.IsNullOrWhiteSpace(model.CustomerEmail))
                        c.Item().Text(model.CustomerEmail);
                    if (!string.IsNullOrWhiteSpace(model.CustomerPhone))
                        c.Item().Text(model.CustomerPhone);
                });

                row.ConstantItem(16);

                row.RelativeItem().Padding(10).Border(1).BorderColor(Colors.Grey.Lighten2).Column(c =>
                {
                    c.Item().Text("Invoice Summary").SemiBold();
                    c.Item().Text($"Subtotal: {FormatMoney(model.SubTotal, model.CurrencyCode)}");
                    c.Item().Text($"Tax ({model.TaxRate.ToString("0.##", CultureInfo.InvariantCulture)}%): {FormatMoney(model.TaxAmount, model.CurrencyCode)}");
                    c.Item().Text($"Discount: {FormatMoney(model.DiscountAmount, model.CurrencyCode)}");
                    c.Item().Text($"Total: {FormatMoney(model.TotalAmount, model.CurrencyCode)}").SemiBold();
                    c.Item().Text($"Paid: {FormatMoney(model.AmountPaid, model.CurrencyCode)}");
                    c.Item().Text($"Balance Due: {FormatMoney(model.BalanceDue, model.CurrencyCode)}").SemiBold().FontColor(model.BalanceDue > 0 ? Colors.Orange.Darken2 : Colors.Green.Darken2);
                });
            });

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(5);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                });

                table.Header(header =>
                {
                    header.Cell().Element(CellHeaderStyle).Text("Description");
                    header.Cell().Element(CellHeaderStyle).AlignRight().Text("Qty");
                    header.Cell().Element(CellHeaderStyle).AlignRight().Text("Unit Price");
                    header.Cell().Element(CellHeaderStyle).AlignRight().Text("Amount");
                });

                foreach (var line in model.Lines)
                {
                    table.Cell().Element(CellBodyStyle).Text(line.Description);
                    table.Cell().Element(CellBodyStyle).AlignRight().Text(line.Quantity.ToString("0.##", CultureInfo.InvariantCulture));
                    table.Cell().Element(CellBodyStyle).AlignRight().Text(FormatMoney(line.UnitPrice, model.CurrencyCode));
                    table.Cell().Element(CellBodyStyle).AlignRight().Text(FormatMoney(line.Amount, model.CurrencyCode));
                }
            });

            if (!string.IsNullOrWhiteSpace(model.Notes))
            {
                column.Item().PaddingTop(4).BorderTop(1).BorderColor(Colors.Grey.Lighten2).PaddingTop(8).Column(c =>
                {
                    c.Item().Text("Notes").SemiBold();
                    c.Item().Text(model.Notes);
                });
            }

            if (!string.IsNullOrWhiteSpace(model.Terms))
            {
                column.Item().PaddingTop(4).Column(c =>
                {
                    c.Item().Text("Terms").SemiBold();
                    c.Item().Text(model.Terms);
                });
            }
        });
    }

    private static string JoinAddress(InvoicePdfDto model)
    {
        var parts = new[]
        {
            model.CustomerAddress,
            model.CustomerCity,
            model.CustomerState,
            model.CustomerZipCode,
            model.CustomerCountry
        }.Where(p => !string.IsNullOrWhiteSpace(p));

        return string.Join(", ", parts);
    }

    private static string FormatMoney(decimal value, string currencyCode)
    {
        return $"{currencyCode} {value.ToString("N2", CultureInfo.InvariantCulture)}";
    }

    private static IContainer CellHeaderStyle(IContainer container)
    {
        return container
            .Background(Colors.Grey.Lighten3)
            .PaddingVertical(8)
            .PaddingHorizontal(6)
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten1);
    }

    private static IContainer CellBodyStyle(IContainer container)
    {
        return container
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten3)
            .PaddingVertical(7)
            .PaddingHorizontal(6);
    }
}
