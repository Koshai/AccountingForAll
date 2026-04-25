using System.Globalization;
using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Accounting.Infrastructure.Services;

public class AccountingPdfService : IAccountingPdfService
{
    private readonly IReportService _reportService;
    private readonly IBillService _billService;
    private readonly IJournalEntryService _journalEntryService;
    private readonly ICustomerService _customerService;
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IConfiguration _configuration;

    public AccountingPdfService(
        IReportService reportService,
        IBillService billService,
        IJournalEntryService journalEntryService,
        ICustomerService customerService,
        IDbContextFactory<AppDbContext> dbFactory,
        IConfiguration configuration)
    {
        _reportService = reportService;
        _billService = billService;
        _journalEntryService = journalEntryService;
        _customerService = customerService;
        _dbFactory = dbFactory;
        _configuration = configuration;
    }

    public async Task<InvoicePdfResultDto> GenerateProfitLossPdfAsync(DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default)
    {
        var report = await _reportService.GetProfitAndLossAsync(from, to, includeSampleData, ct);
        var bytes = BuildDocument("Profit & Loss", c =>
        {
            c.Item().Text($"Period: {from:MMM d, yyyy} - {to:MMM d, yyyy}");
            c.Item().PaddingTop(10).Element(_ => RenderReportSections(_, report.Sections, "USD"));
            c.Item().PaddingTop(8).Text($"Net Result: {FormatMoney(report.GrandTotal, "USD")}").Bold();
        });

        return CreateResult($"profit-loss-{from:yyyyMMdd}-{to:yyyyMMdd}.pdf", bytes);
    }

    public async Task<InvoicePdfResultDto> GenerateBalanceSheetPdfAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default)
    {
        var report = await _reportService.GetBalanceSheetAsync(asOfDate, includeSampleData, ct);
        var bytes = BuildDocument("Balance Sheet", c =>
        {
            c.Item().Text($"As of: {asOfDate:MMM d, yyyy}");
            c.Item().PaddingTop(10).Element(_ => RenderReportSections(_, report.Sections, "USD"));
            c.Item().PaddingTop(8).Text($"Total Equity Position: {FormatMoney(report.GrandTotal, "USD")}").Bold();
        });

        return CreateResult($"balance-sheet-{asOfDate:yyyyMMdd}.pdf", bytes);
    }

    public async Task<InvoicePdfResultDto> GenerateGeneralLedgerPdfAsync(int accountId, DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default)
    {
        var ledger = await _reportService.GetGeneralLedgerAsync(accountId, from, to, includeSampleData, ct);
        var bytes = BuildDocument("General Ledger", c =>
        {
            c.Item().Text($"{ledger.AccountNumber} - {ledger.AccountName}").Bold();
            c.Item().Text($"Period: {from:MMM d, yyyy} - {to:MMM d, yyyy}");
            c.Item().PaddingTop(8).Text($"Opening Balance: {FormatMoney(ledger.OpeningBalance, "USD")}");

            c.Item().PaddingTop(10).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(4);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                });
                table.Header(header =>
                {
                    header.Cell().Element(CellHeader).Text("Date");
                    header.Cell().Element(CellHeader).Text("Entry #");
                    header.Cell().Element(CellHeader).Text("Description");
                    header.Cell().Element(CellHeader).AlignRight().Text("Debit");
                    header.Cell().Element(CellHeader).AlignRight().Text("Credit");
                    header.Cell().Element(CellHeader).AlignRight().Text("Balance");
                });

                foreach (var tx in ledger.Transactions)
                {
                    table.Cell().Element(CellBody).Text(tx.Date.ToString("yyyy-MM-dd"));
                    table.Cell().Element(CellBody).Text(tx.EntryNumber);
                    table.Cell().Element(CellBody).Text(tx.Description ?? "-");
                    table.Cell().Element(CellBody).AlignRight().Text(tx.Debit > 0 ? FormatMoney(tx.Debit, "USD") : "-");
                    table.Cell().Element(CellBody).AlignRight().Text(tx.Credit > 0 ? FormatMoney(tx.Credit, "USD") : "-");
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(tx.RunningBalance, "USD"));
                }
            });

            c.Item().PaddingTop(8).Text($"Closing Balance: {FormatMoney(ledger.ClosingBalance, "USD")}").Bold();
        });

        return CreateResult($"general-ledger-{ledger.AccountNumber}-{from:yyyyMMdd}-{to:yyyyMMdd}.pdf", bytes);
    }

    public async Task<InvoicePdfResultDto> GenerateTrialBalancePdfAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default)
    {
        var report = await _reportService.GetTrialBalanceAsync(asOfDate, includeSampleData, ct);
        var bytes = BuildDocument("Trial Balance", c =>
        {
            c.Item().Text($"As of: {asOfDate:MMM d, yyyy}");
            c.Item().PaddingTop(6).Text("How to read this report: if total debits equal total credits, your books are mathematically balanced.").Italic().FontColor(Colors.Grey.Darken1);
            c.Item().PaddingTop(10).Table(table =>
            {
                table.ColumnsDefinition(columns => { columns.RelativeColumn(2); columns.RelativeColumn(4); columns.RelativeColumn(2); columns.RelativeColumn(2); });
                table.Header(h =>
                {
                    h.Cell().Element(CellHeader).Text("Account #");
                    h.Cell().Element(CellHeader).Text("Account");
                    h.Cell().Element(CellHeader).AlignRight().Text("Debit");
                    h.Cell().Element(CellHeader).AlignRight().Text("Credit");
                });
                foreach (var line in report.Lines)
                {
                    table.Cell().Element(CellBody).Text(line.AccountNumber);
                    table.Cell().Element(CellBody).Text(line.AccountName);
                    table.Cell().Element(CellBody).AlignRight().Text(line.Debit > 0 ? FormatMoney(line.Debit, "USD") : "-");
                    table.Cell().Element(CellBody).AlignRight().Text(line.Credit > 0 ? FormatMoney(line.Credit, "USD") : "-");
                }
                table.Cell().ColumnSpan(2).Element(CellBody).AlignRight().Text("Totals").Bold();
                table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(report.TotalDebits, "USD")).Bold();
                table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(report.TotalCredits, "USD")).Bold();
            });
            c.Item().PaddingTop(6).Text("What to do next: if totals do not match, review recent journal entries for swapped debit/credit amounts or incorrect account selection.").FontSize(9).FontColor(Colors.Grey.Darken1);
        });

        return CreateResult($"trial-balance-{asOfDate:yyyyMMdd}.pdf", bytes);
    }

    public async Task<InvoicePdfResultDto> GenerateAccountsReceivableAgingPdfAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default) =>
        await GenerateAgingPdfAsync("A/R Aging", await _reportService.GetAccountsReceivableAgingAsync(asOfDate, includeSampleData, ct), $"ar-aging-{asOfDate:yyyyMMdd}.pdf");

    public async Task<InvoicePdfResultDto> GenerateAccountsPayableAgingPdfAsync(DateTime asOfDate, bool includeSampleData = false, CancellationToken ct = default) =>
        await GenerateAgingPdfAsync("A/P Aging", await _reportService.GetAccountsPayableAgingAsync(asOfDate, includeSampleData, ct), $"ap-aging-{asOfDate:yyyyMMdd}.pdf");

    public async Task<InvoicePdfResultDto> GenerateBillPdfAsync(int billId, CancellationToken ct = default)
    {
        var bill = await _billService.GetBillByIdAsync(billId, ct)
            ?? throw new KeyNotFoundException("Bill not found.");

        var bytes = BuildDocument("Bill", c =>
        {
            c.Item().Text($"Bill #: {bill.BillNumber}").Bold();
            c.Item().Text($"Vendor: {bill.VendorName}");
            c.Item().Text($"Bill Date: {bill.BillDate:MMM d, yyyy} | Due: {bill.DueDate:MMM d, yyyy}");
            c.Item().Text($"Status: {bill.StatusName}");

            c.Item().PaddingTop(10).Table(table =>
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
                    header.Cell().Element(CellHeader).Text("Description");
                    header.Cell().Element(CellHeader).AlignRight().Text("Qty");
                    header.Cell().Element(CellHeader).AlignRight().Text("Unit");
                    header.Cell().Element(CellHeader).AlignRight().Text("Amount");
                });
                foreach (var line in bill.Lines)
                {
                    table.Cell().Element(CellBody).Text(line.Description);
                    table.Cell().Element(CellBody).AlignRight().Text(line.Quantity.ToString("0.##", CultureInfo.InvariantCulture));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(line.UnitPrice, "USD"));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(line.Amount, "USD"));
                }
            });

            c.Item().PaddingTop(8).Text($"Subtotal: {FormatMoney(bill.SubTotal, "USD")}");
            c.Item().Text($"Tax: {FormatMoney(bill.TaxAmount, "USD")}");
            c.Item().Text($"Total: {FormatMoney(bill.TotalAmount, "USD")}").Bold();
            c.Item().Text($"Paid: {FormatMoney(bill.AmountPaid, "USD")}");
            c.Item().Text($"Balance Due: {FormatMoney(bill.BalanceDue, "USD")}").Bold();
        });

        return CreateResult($"bill-{bill.BillNumber}.pdf", bytes);
    }

    public async Task<InvoicePdfResultDto> GenerateJournalEntryPdfAsync(int entryId, CancellationToken ct = default)
    {
        var entry = await _journalEntryService.GetEntryByIdAsync(entryId, ct)
            ?? throw new KeyNotFoundException("Journal entry not found.");

        var bytes = BuildDocument("Journal Entry", c =>
        {
            c.Item().Text($"Entry #: {entry.EntryNumber}").Bold();
            c.Item().Text($"Date: {entry.EntryDate:MMM d, yyyy}");
            c.Item().Text($"Status: {entry.StatusName}");
            if (!string.IsNullOrWhiteSpace(entry.Description))
                c.Item().Text($"Description: {entry.Description}");
            if (!string.IsNullOrWhiteSpace(entry.Reference))
                c.Item().Text($"Reference: {entry.Reference}");

            c.Item().PaddingTop(10).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(4);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(3);
                });
                table.Header(header =>
                {
                    header.Cell().Element(CellHeader).Text("Account #");
                    header.Cell().Element(CellHeader).Text("Account");
                    header.Cell().Element(CellHeader).AlignRight().Text("Debit");
                    header.Cell().Element(CellHeader).AlignRight().Text("Credit");
                    header.Cell().Element(CellHeader).Text("Memo");
                });
                foreach (var line in entry.Lines)
                {
                    table.Cell().Element(CellBody).Text(line.AccountNumber);
                    table.Cell().Element(CellBody).Text(line.AccountName);
                    table.Cell().Element(CellBody).AlignRight().Text(line.DebitAmount > 0 ? FormatMoney(line.DebitAmount, "USD") : "-");
                    table.Cell().Element(CellBody).AlignRight().Text(line.CreditAmount > 0 ? FormatMoney(line.CreditAmount, "USD") : "-");
                    table.Cell().Element(CellBody).Text(line.Memo ?? "-");
                }
            });

            c.Item().PaddingTop(8).Text($"Total Debits: {FormatMoney(entry.TotalDebits, "USD")}");
            c.Item().Text($"Total Credits: {FormatMoney(entry.TotalCredits, "USD")}");
            c.Item().Text($"Balanced: {(entry.IsBalanced ? "Yes" : "No")}").Bold();
        });

        return CreateResult($"journal-entry-{entry.EntryNumber}.pdf", bytes);
    }

    public async Task<InvoicePdfResultDto> GenerateCustomerStatementPdfAsync(int customerId, DateTime from, DateTime to, bool includeSampleData = false, CancellationToken ct = default)
    {
        from = DateTimeUtcHelper.EnsureUtc(from);
        to = DateTimeUtcHelper.EnsureUtc(to);
        if (to < from)
            throw new InvalidOperationException("'To' date must be on or after 'from' date for customer statement.");

        var customer = await _customerService.GetCustomerByIdAsync(customerId, ct)
            ?? throw new KeyNotFoundException("Customer not found.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var invoices = await db.Invoices
            .AsNoTracking()
            .Where(i => i.CustomerId == customerId && i.IssueDate >= from && i.IssueDate <= to)
            .Where(i => includeSampleData || !(i.Notes ?? string.Empty).Contains("[SampleData:SweetCrumbs]"))
            .OrderBy(i => i.IssueDate)
            .Select(i => new
            {
                i.InvoiceNumber,
                i.IssueDate,
                i.DueDate,
                i.TotalAmount,
                i.AmountPaid,
                BalanceDue = i.TotalAmount - i.AmountPaid,
                i.Status
            })
            .ToListAsync(ct);

        var bytes = BuildDocument("Customer Statement", c =>
        {
            c.Item().Text(customer.Name).Bold();
            if (!string.IsNullOrWhiteSpace(customer.Email))
                c.Item().Text(customer.Email);
            c.Item().Text($"Period: {from:MMM d, yyyy} - {to:MMM d, yyyy}");

            c.Item().PaddingTop(10).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(2);
                });
                table.Header(header =>
                {
                    header.Cell().Element(CellHeader).Text("Invoice");
                    header.Cell().Element(CellHeader).Text("Issue");
                    header.Cell().Element(CellHeader).Text("Due");
                    header.Cell().Element(CellHeader).AlignRight().Text("Total");
                    header.Cell().Element(CellHeader).AlignRight().Text("Paid");
                    header.Cell().Element(CellHeader).AlignRight().Text("Balance");
                });

                foreach (var inv in invoices)
                {
                    table.Cell().Element(CellBody).Text(inv.InvoiceNumber);
                    table.Cell().Element(CellBody).Text(inv.IssueDate.ToString("yyyy-MM-dd"));
                    table.Cell().Element(CellBody).Text(inv.DueDate.ToString("yyyy-MM-dd"));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(inv.TotalAmount, "USD"));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(inv.AmountPaid, "USD"));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(inv.BalanceDue, "USD"));
                }
            });

            var total = invoices.Sum(x => x.TotalAmount);
            var paid = invoices.Sum(x => x.AmountPaid);
            var balance = invoices.Sum(x => x.BalanceDue);
            c.Item().PaddingTop(8).Text($"Statement Total: {FormatMoney(total, "USD")}");
            c.Item().Text($"Amount Paid: {FormatMoney(paid, "USD")}");
            c.Item().Text($"Outstanding Balance: {FormatMoney(balance, "USD")}").Bold();
        });

        return CreateResult($"customer-statement-{customer.Name.Replace(" ", "-").ToLowerInvariant()}-{from:yyyyMMdd}-{to:yyyyMMdd}.pdf", bytes);
    }

    private byte[] BuildDocument(string title, Action<ColumnDescriptor> contentBuilder)
    {
        var appName = _configuration["Pdf:AppName"] ?? "LedgerLite";
        var footerText = _configuration["Pdf:FooterText"] ?? "Generated by LedgerLite";

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(c =>
                {
                    c.Item().Text(appName).FontSize(16).SemiBold();
                    c.Item().Text(title).FontSize(13).FontColor(Colors.Blue.Darken2);
                });

                page.Content().PaddingVertical(10).Column(contentBuilder);
                page.Footer().AlignCenter().Text($"{footerText} | {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC").FontSize(9).FontColor(Colors.Grey.Darken1);
            });
        }).GeneratePdf();
    }

    private static InvoicePdfResultDto CreateResult(string fileName, byte[] bytes)
    {
        return new InvoicePdfResultDto
        {
            FileName = fileName,
            Content = bytes,
            ContentType = "application/pdf"
        };
    }

    private static string FormatMoney(decimal value, string currencyCode)
    {
        return $"{currencyCode} {value:N2}";
    }

    private static void RenderReportSections(IContainer container, IEnumerable<ReportSectionDto> sections, string currencyCode)
    {
        container.Column(col =>
        {
            foreach (var section in sections)
            {
                col.Item().PaddingTop(6).Text(section.Title).Bold();
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(6);
                        columns.RelativeColumn(2);
                    });
                    table.Header(header =>
                    {
                        header.Cell().Element(CellHeader).Text("Account #");
                        header.Cell().Element(CellHeader).Text("Account");
                        header.Cell().Element(CellHeader).AlignRight().Text("Amount");
                    });
                    foreach (var line in section.Lines)
                    {
                        table.Cell().Element(CellBody).Text(line.AccountNumber);
                        table.Cell().Element(CellBody).Text(line.AccountName);
                        table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(line.Balance, currencyCode));
                    }
                    table.Cell().ColumnSpan(2).Element(CellBody).AlignRight().Text("Section Total").Bold();
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(section.SectionTotal, currencyCode)).Bold();
                });
            }
        });
    }

    private static IContainer CellHeader(IContainer container)
    {
        return container
            .Background(Colors.Grey.Lighten3)
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten1)
            .PaddingVertical(6)
            .PaddingHorizontal(5);
    }

    private static IContainer CellBody(IContainer container)
    {
        return container
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten3)
            .PaddingVertical(6)
            .PaddingHorizontal(5);
    }

    private Task<InvoicePdfResultDto> GenerateAgingPdfAsync(string title, AgingReportDto report, string fileName)
    {
        var bytes = BuildDocument(title, c =>
        {
            c.Item().Text($"As of: {report.AsOfDate:MMM d, yyyy}");
            c.Item().PaddingTop(6).Text("How to read this report: older buckets indicate balances that have been outstanding longer and may need priority follow-up.").Italic().FontColor(Colors.Grey.Darken1);
            c.Item().PaddingTop(10).Table(table =>
            {
                table.ColumnsDefinition(columns => { columns.RelativeColumn(3); columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(1); columns.RelativeColumn(1); });
                table.Header(h =>
                {
                    h.Cell().Element(CellHeader).Text("Name");
                    h.Cell().Element(CellHeader).AlignRight().Text("Current");
                    h.Cell().Element(CellHeader).AlignRight().Text("1-30");
                    h.Cell().Element(CellHeader).AlignRight().Text("31-60");
                    h.Cell().Element(CellHeader).AlignRight().Text("61-90");
                    h.Cell().Element(CellHeader).AlignRight().Text(">90");
                });
                foreach (var line in report.Lines)
                {
                    table.Cell().Element(CellBody).Text(line.Name);
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(line.Current, "USD"));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(line.Days1To30, "USD"));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(line.Days31To60, "USD"));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(line.Days61To90, "USD"));
                    table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(line.DaysOver90, "USD"));
                }
                table.Cell().Element(CellBody).Text("Totals").Bold();
                table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(report.Current, "USD")).Bold();
                table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(report.Days1To30, "USD")).Bold();
                table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(report.Days31To60, "USD")).Bold();
                table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(report.Days61To90, "USD")).Bold();
                table.Cell().Element(CellBody).AlignRight().Text(FormatMoney(report.DaysOver90, "USD")).Bold();
            });
            c.Item().PaddingTop(6).Text("What to do next: contact or pay oldest items first, then schedule current balances based on your normal collection/payment plan.").FontSize(9).FontColor(Colors.Grey.Darken1);
        });

        return Task.FromResult(CreateResult(fileName, bytes));
    }
}
