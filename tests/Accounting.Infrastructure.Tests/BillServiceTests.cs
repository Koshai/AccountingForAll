using Accounting.Application.DTOs;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Accounting.Infrastructure.Tests.TestSupport;
using static Accounting.Infrastructure.Tests.TestSupport.TestDb;

namespace Accounting.Infrastructure.Tests;

public class BillServiceTests
{
    [Fact]
    public async Task CreateBillAsync_WhenNoLines_Throws()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(CreateBillAsync_WhenNoLines_Throws));
        await SeedTenantAsync(factory, tenantId);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Vendors.Add(new Vendor { TenantId = tenantId, Name = "Vendor A", Email = "vendor@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new BillService(factory, tenantService);
        var dto = new CreateBillDto
        {
            VendorId = 1,
            BillDate = DateTime.UtcNow,
            DueDate = DateTime.UtcNow.AddDays(10),
            TaxRate = 0,
            Lines = []
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CreateBillAsync(dto));
    }

    [Fact]
    public async Task CreateBillAsync_WithTax_CreatesBalancedJournalEntry()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(CreateBillAsync_WithTax_CreatesBalancedJournalEntry));
        await SeedTenantAsync(factory, tenantId);

        var expenseId = await AddAccountAsync(factory, tenantId, "6000", "Office Supplies", AccountType.Expense, isSystem: true);
        var apId = await AddAccountAsync(factory, tenantId, "2000", "Accounts Payable", AccountType.Liability, isSystem: true);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Vendors.Add(new Vendor { TenantId = tenantId, Name = "Vendor A", Email = "vendor@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new BillService(factory, tenantService);
        var bill = await sut.CreateBillAsync(new CreateBillDto
        {
            VendorId = 1,
            BillDate = new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 2, 25, 0, 0, 0, DateTimeKind.Utc),
            TaxRate = 10m,
            Lines = [new CreateBillLineDto { Description = "Supplies", Quantity = 1, UnitPrice = 100m, AccountId = expenseId }]
        });

        await using var verifyDb = await factory.CreateDbContextAsync();
        var je = await verifyDb.JournalEntries
            .Include(j => j.Lines)
            .FirstAsync(j => j.SourceBillId == bill.Id);

        Assert.Equal(je.Lines.Sum(l => l.DebitAmount), je.Lines.Sum(l => l.CreditAmount));
        Assert.Contains(je.Lines, l => l.AccountId == apId && l.CreditAmount == 110m);
    }

    [Fact]
    public async Task RecordPaymentAsync_WithDepositAccount_PostsFromSelectedBankAccount()
    {
        var (factory, tenantService, tenantId) = CreateFactory(nameof(RecordPaymentAsync_WithDepositAccount_PostsFromSelectedBankAccount));
        await SeedTenantAsync(factory, tenantId);

        var expenseId = await AddAccountAsync(factory, tenantId, "6000", "Office Supplies", AccountType.Expense, isSystem: true);
        var apId = await AddAccountAsync(factory, tenantId, "2000", "Accounts Payable", AccountType.Liability, isSystem: true);
        _ = await AddAccountAsync(factory, tenantId, "1000", "Cash", AccountType.Asset, isSystem: true);
        var bankId = await AddAccountAsync(factory, tenantId, "1010", "Checking", AccountType.Asset, isSystem: false);

        await using (var db = await factory.CreateDbContextAsync())
        {
            db.Vendors.Add(new Vendor { TenantId = tenantId, Name = "Vendor A", Email = "vendor@example.com" });
            await db.SaveChangesAsync();
        }

        var sut = new BillService(factory, tenantService);
        var bill = await sut.CreateBillAsync(new CreateBillDto
        {
            VendorId = 1,
            BillDate = DateTime.UtcNow.Date,
            DueDate = DateTime.UtcNow.Date.AddDays(5),
            TaxRate = 0,
            Lines = [new CreateBillLineDto { Description = "Supplies", Quantity = 1, UnitPrice = 100m, AccountId = expenseId }]
        });

        await sut.RecordPaymentAsync(bill.Id, 100m, PaymentMethod.BankTransfer, DateTime.UtcNow, bankId);

        await using var verifyDb = await factory.CreateDbContextAsync();
        var payment = await verifyDb.Payments.FirstAsync(p => p.BillId == bill.Id);
        var paymentJe = await verifyDb.JournalEntries
            .Include(j => j.Lines)
            .OrderByDescending(j => j.Id)
            .FirstAsync(j => j.SourceBillId == bill.Id && j.Description.Contains("Payment to vendor"));

        Assert.Equal(bankId, payment.DepositAccountId);
        Assert.Contains(paymentJe.Lines, l => l.AccountId == apId && l.DebitAmount == 100m);
        Assert.Contains(paymentJe.Lines, l => l.AccountId == bankId && l.CreditAmount == 100m);
    }
}
