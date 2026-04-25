using Accounting.Application.DTOs;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Accounting.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Accounting.Infrastructure.Tests.TestSupport;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class InvoiceServiceTests
{
    [Fact]
    public async Task CreateInvoiceAsync_WhenDueDateBeforeIssueDate_Throws()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(CreateInvoiceAsync_WhenDueDateBeforeIssueDate_Throws));
        await SeedTenantAsync(factory, tenantId);

        await AddAccountAsync(factory, tenantId, "1100", "Accounts Receivable", Domain.Enums.AccountType.Asset, isSystem: true);
        await AddAccountAsync(factory, tenantId, "4000", "Sales Revenue", Domain.Enums.AccountType.Revenue, isSystem: true);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Customers.Add(new Customer { TenantId = tenantId, Name = "Customer A", Email = "a@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new InvoiceService(factory, tenantService);
        var dto = new CreateInvoiceDto
        {
            CustomerId = 1,
            IssueDate = new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            TaxRate = 0,
            Lines = [new CreateInvoiceLineDto { Description = "Work", Quantity = 1, UnitPrice = 100 }]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateInvoiceAsync(dto));
    }

    [Fact]
    public async Task CreateInvoiceAsync_WithTax_PostsRevenueAndTaxLiabilitySeparately()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(CreateInvoiceAsync_WithTax_PostsRevenueAndTaxLiabilitySeparately));
        await SeedTenantAsync(factory, tenantId);

        var arId = await AddAccountAsync(factory, tenantId, "1100", "Accounts Receivable", AccountType.Asset, isSystem: true);
        var revenueId = await AddAccountAsync(factory, tenantId, "4000", "Sales Revenue", AccountType.Revenue, isSystem: true);
        var salesTaxPayableId = await AddAccountAsync(factory, tenantId, "2200", "Sales Tax Payable", AccountType.Liability, isSystem: true);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Customers.Add(new Customer { TenantId = tenantId, Name = "Customer A", Email = "a@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new InvoiceService(factory, tenantService);
        var invoice = await sut.CreateInvoiceAsync(new CreateInvoiceDto
        {
            CustomerId = 1,
            IssueDate = new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 2, 20, 0, 0, 0, DateTimeKind.Utc),
            TaxRate = 10,
            Lines =
            [
                new CreateInvoiceLineDto { Description = "Service A", Quantity = 1, UnitPrice = 100, AccountId = revenueId }
            ]
        });

        await using var verifyDb = await factory.CreateDbContextAsync();
        var je = await verifyDb.JournalEntries
            .Include(j => j.Lines)
            .FirstAsync(j => j.SourceInvoiceId == invoice.Id);

        Assert.Equal(110m, je.Lines.Sum(l => l.DebitAmount));
        Assert.Equal(110m, je.Lines.Sum(l => l.CreditAmount));
        Assert.Contains(je.Lines, l => l.AccountId == arId && l.DebitAmount == 110m && l.CreditAmount == 0m);
        Assert.Contains(je.Lines, l => l.AccountId == revenueId && l.CreditAmount == 100m);
        Assert.Contains(je.Lines, l => l.AccountId == salesTaxPayableId && l.CreditAmount == 10m);
    }

    [Fact]
    public async Task RecordPaymentAsync_WithDepositAccount_PostsToSelectedBankAccount()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(RecordPaymentAsync_WithDepositAccount_PostsToSelectedBankAccount));
        await SeedTenantAsync(factory, tenantId);

        var arId = await AddAccountAsync(factory, tenantId, "1100", "Accounts Receivable", AccountType.Asset, isSystem: true);
        var revenueId = await AddAccountAsync(factory, tenantId, "4000", "Sales Revenue", AccountType.Revenue, isSystem: true);
        _ = await AddAccountAsync(factory, tenantId, "1000", "Cash", AccountType.Asset, isSystem: true);
        var checkingId = await AddAccountAsync(factory, tenantId, "1010", "Checking", AccountType.Asset, isSystem: false);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Customers.Add(new Customer { TenantId = tenantId, Name = "Customer A", Email = "a@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new InvoiceService(factory, tenantService);
        var invoice = await sut.CreateInvoiceAsync(new CreateInvoiceDto
        {
            CustomerId = 1,
            IssueDate = new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 2, 20, 0, 0, 0, DateTimeKind.Utc),
            TaxRate = 0,
            Lines = [new CreateInvoiceLineDto { Description = "Service A", Quantity = 1, UnitPrice = 100, AccountId = revenueId }]
        });

        await sut.RecordPaymentAsync(invoice.Id, 100m, PaymentMethod.BankTransfer, DateTime.UtcNow, checkingId);

        await using var verifyDb = await factory.CreateDbContextAsync();
        var payment = await verifyDb.Payments.FirstAsync(p => p.InvoiceId == invoice.Id);
        var paymentJe = await verifyDb.JournalEntries
            .Include(j => j.Lines)
            .OrderByDescending(j => j.Id)
            .FirstAsync(j => j.SourceInvoiceId == invoice.Id && j.Description.Contains("Payment received"));

        Assert.Equal(checkingId, payment.DepositAccountId);
        Assert.Contains(paymentJe.Lines, l => l.AccountId == checkingId && l.DebitAmount == 100m);
        Assert.Contains(paymentJe.Lines, l => l.AccountId == arId && l.CreditAmount == 100m);
    }

    [Fact]
    public async Task CreateInvoiceAsync_WhenUserIsViewer_Throws()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(CreateInvoiceAsync_WhenUserIsViewer_Throws));
        tenantService.SetCurrentTenantRole(Accounting.Domain.Enums.TenantRole.Viewer);
        await SeedTenantAsync(factory, tenantId);

        var revenueId = await AddAccountAsync(factory, tenantId, "4000", "Sales Revenue", AccountType.Revenue, isSystem: true);
        await AddAccountAsync(factory, tenantId, "1100", "Accounts Receivable", AccountType.Asset, isSystem: true);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Customers.Add(new Customer { TenantId = tenantId, Name = "Customer A", Email = "a@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new InvoiceService(factory, tenantService);
        var dto = new CreateInvoiceDto
        {
            CustomerId = 1,
            IssueDate = DateTime.UtcNow.Date,
            DueDate = DateTime.UtcNow.Date.AddDays(5),
            TaxRate = 0,
            Lines = [new CreateInvoiceLineDto { Description = "Work", Quantity = 1, UnitPrice = 100, AccountId = revenueId }]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateInvoiceAsync(dto));
    }
}
