using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Data;

public static class SampleCompanySeeder
{
    public static async Task<bool> SeedSampleCompanyAsync(AppDbContext context, Guid tenantId)
    {
        if (await context.Customers.IgnoreQueryFilters().AnyAsync(c => c.TenantId == tenantId))
            return false;

        var accounts = await context.Accounts.IgnoreQueryFilters()
            .Where(a => a.TenantId == tenantId)
            .ToListAsync();

        if (accounts.Count == 0)
            throw new InvalidOperationException(
                "No chart of accounts found for this tenant. Accounts should be auto-created when the tenant is created.");

        Account Acct(string number) => accounts.First(a => a.AccountNumber == number);
        var cash = Acct("1010");
        var ar = Acct("1100");
        var ap = Acct("2000");
        var salesRev = Acct("4000");
        var cogs = Acct("5000");
        var rent = Acct("6000");
        var utilities = Acct("6100");
        var deprecExp = Acct("6800");
        var accumDepr = Acct("1510");

        var today = DateTime.UtcNow.Date;

        // ── Stage 1: Customers & Vendors ─────────────────────────────────────

        var sunrise = new Customer
        {
            TenantId = tenantId, Name = "Sunrise Cafe",
            Email = "orders@sunrisecafe.com", Phone = "(555) 234-5678",
            Address = "42 Morning Ave", City = "Springfield", State = "IL", ZipCode = "62701", Country = "US",
            PaymentTermDays = 30, Notes = "Regular wholesale buyer — orders every Monday"
        };
        var emily = new Customer
        {
            TenantId = tenantId, Name = "Emily's Wedding Planning",
            Email = "emily@weddingplans.com", Phone = "(555) 876-5432",
            Address = "100 Celebration Blvd", City = "Springfield", State = "IL", ZipCode = "62702", Country = "US",
            PaymentTermDays = 15, Notes = "Occasional large custom cake orders"
        };
        var market = new Customer
        {
            TenantId = tenantId, Name = "Downtown Farmers Market",
            Email = "booth@farmersmarket.org", Phone = "(555) 111-2222",
            Address = "1 Market Square", City = "Springfield", State = "IL", ZipCode = "62703", Country = "US",
            PaymentTermDays = 0, Notes = "Weekly Saturday booth — payment on delivery"
        };
        context.Customers.AddRange(sunrise, emily, market);

        var flourCo = new Vendor
        {
            TenantId = tenantId, Name = "Golden Grain Flour Co.",
            Email = "sales@goldengrain.com", Phone = "(555) 300-4000",
            Address = "500 Mill Road", City = "Decatur", State = "IL", ZipCode = "62521", Country = "US",
            PaymentTermDays = 30, Notes = "Primary flour and dry goods supplier"
        };
        var dairyFresh = new Vendor
        {
            TenantId = tenantId, Name = "Dairy Fresh Supplies",
            Email = "orders@dairyfresh.com", Phone = "(555) 400-5000",
            Address = "88 Farm Lane", City = "Champaign", State = "IL", ZipCode = "61820", Country = "US",
            PaymentTermDays = 15, Notes = "Butter, cream, eggs — delivers twice weekly"
        };
        var cityUtil = new Vendor
        {
            TenantId = tenantId, Name = "City Utilities Inc.",
            Email = "billing@cityutilities.gov", Phone = "(555) 600-7000",
            Address = "1 Government Plaza", City = "Springfield", State = "IL", ZipCode = "62701", Country = "US",
            PaymentTermDays = 0, Notes = "Monthly electricity and water"
        };
        context.Vendors.AddRange(flourCo, dairyFresh, cityUtil);
        await context.SaveChangesAsync();

        // ── Stage 2: Invoices & Bills (need IDs before creating payments) ────

        int jeNum = 0;
        string NextJE() => $"JE-{++jeNum:D5}";

        var inv1Date = today.AddDays(-45);
        var inv1 = new Invoice
        {
            TenantId = tenantId, InvoiceNumber = "INV-00001", CustomerId = sunrise.Id,
            IssueDate = inv1Date, DueDate = inv1Date.AddDays(30),
            SubTotal = 375m, TaxRate = 0, TaxAmount = 0, DiscountAmount = 0,
            TotalAmount = 375m, AmountPaid = 375m, Status = InvoiceStatus.Paid,
            Notes = "Weekly wholesale order — bread and pastries",
            Lines =
            [
                new InvoiceLine { Description = "Sourdough Bread Loaves", Quantity = 50, UnitPrice = 4.50m, Amount = 225m, AccountId = salesRev.Id },
                new InvoiceLine { Description = "Assorted Pastries", Quantity = 20, UnitPrice = 7.50m, Amount = 150m, AccountId = salesRev.Id }
            ]
        };

        var inv2Date = today.AddDays(-10);
        var inv2 = new Invoice
        {
            TenantId = tenantId, InvoiceNumber = "INV-00002", CustomerId = emily.Id,
            IssueDate = inv2Date, DueDate = inv2Date.AddDays(15),
            SubTotal = 850m, TaxRate = 0, TaxAmount = 0, DiscountAmount = 0,
            TotalAmount = 850m, AmountPaid = 0, Status = InvoiceStatus.Sent,
            Notes = "Custom 3-tier wedding cake — vanilla with buttercream roses",
            Lines =
            [
                new InvoiceLine { Description = "Custom 3-Tier Wedding Cake", Quantity = 1, UnitPrice = 750m, Amount = 750m, AccountId = salesRev.Id },
                new InvoiceLine { Description = "Delivery & Setup", Quantity = 1, UnitPrice = 100m, Amount = 100m, AccountId = salesRev.Id }
            ]
        };

        var inv3Date = today.AddDays(-21);
        var inv3 = new Invoice
        {
            TenantId = tenantId, InvoiceNumber = "INV-00003", CustomerId = market.Id,
            IssueDate = inv3Date, DueDate = inv3Date,
            SubTotal = 220m, TaxRate = 0, TaxAmount = 0, DiscountAmount = 0,
            TotalAmount = 220m, AmountPaid = 220m, Status = InvoiceStatus.Paid,
            Notes = "Saturday booth — assorted pastries and muffins",
            Lines =
            [
                new InvoiceLine { Description = "Assorted Muffins (blueberry, chocolate)", Quantity = 24, UnitPrice = 4.00m, Amount = 96m, AccountId = salesRev.Id },
                new InvoiceLine { Description = "Croissants (plain & almond)", Quantity = 20, UnitPrice = 5.00m, Amount = 100m, AccountId = salesRev.Id },
                new InvoiceLine { Description = "Cinnamon Rolls", Quantity = 8, UnitPrice = 3.00m, Amount = 24m, AccountId = salesRev.Id }
            ]
        };

        var inv4 = new Invoice
        {
            TenantId = tenantId, InvoiceNumber = "INV-00004", CustomerId = sunrise.Id,
            IssueDate = today, DueDate = today.AddDays(30),
            SubTotal = 264m, TaxRate = 0, TaxAmount = 0, DiscountAmount = 0,
            TotalAmount = 264m, AmountPaid = 0, Status = InvoiceStatus.Draft,
            Notes = "This week's order — ready to send",
            Lines =
            [
                new InvoiceLine { Description = "Sourdough Bread Loaves", Quantity = 30, UnitPrice = 4.50m, Amount = 135m, AccountId = salesRev.Id },
                new InvoiceLine { Description = "Butter Croissants", Quantity = 12, UnitPrice = 6.00m, Amount = 72m, AccountId = salesRev.Id },
                new InvoiceLine { Description = "Chocolate Croissants", Quantity = 12, UnitPrice = 4.75m, Amount = 57m, AccountId = salesRev.Id }
            ]
        };

        context.Invoices.AddRange(inv1, inv2, inv3, inv4);

        var bill1Date = today.AddDays(-40);
        var bill1 = new Bill
        {
            TenantId = tenantId, BillNumber = "BILL-00001", VendorId = flourCo.Id,
            BillDate = bill1Date, DueDate = bill1Date.AddDays(30),
            SubTotal = 340m, TaxRate = 0, TaxAmount = 0,
            TotalAmount = 340m, AmountPaid = 340m, Status = BillStatus.Paid,
            Notes = "Monthly flour and dry goods order",
            Lines =
            [
                new BillLine { Description = "All-Purpose Flour (200 lbs)", Quantity = 4, UnitPrice = 65m, Amount = 260m, AccountId = cogs.Id },
                new BillLine { Description = "Active Dry Yeast (bulk)", Quantity = 10, UnitPrice = 8m, Amount = 80m, AccountId = cogs.Id }
            ]
        };

        var bill2Date = today.AddDays(-8);
        var bill2 = new Bill
        {
            TenantId = tenantId, BillNumber = "BILL-00002", VendorId = dairyFresh.Id,
            BillDate = bill2Date, DueDate = bill2Date.AddDays(15),
            SubTotal = 185m, TaxRate = 0, TaxAmount = 0,
            TotalAmount = 185m, AmountPaid = 0, Status = BillStatus.Received,
            Notes = "Weekly dairy delivery",
            Lines =
            [
                new BillLine { Description = "Unsalted Butter (20 lbs)", Quantity = 20, UnitPrice = 4.50m, Amount = 90m, AccountId = cogs.Id },
                new BillLine { Description = "Heavy Cream (5 gal)", Quantity = 5, UnitPrice = 9m, Amount = 45m, AccountId = cogs.Id },
                new BillLine { Description = "Farm Eggs (10 dozen)", Quantity = 10, UnitPrice = 5m, Amount = 50m, AccountId = cogs.Id }
            ]
        };

        var bill3Date = today.AddDays(-30);
        var bill3 = new Bill
        {
            TenantId = tenantId, BillNumber = "BILL-00003", VendorId = cityUtil.Id,
            BillDate = bill3Date, DueDate = bill3Date,
            SubTotal = 210m, TaxRate = 0, TaxAmount = 0,
            TotalAmount = 210m, AmountPaid = 210m, Status = BillStatus.Paid,
            Notes = "Monthly electricity and water",
            Lines =
            [
                new BillLine { Description = "Electricity — Commercial Kitchen", Quantity = 1, UnitPrice = 175m, Amount = 175m, AccountId = utilities.Id },
                new BillLine { Description = "Water & Sewer", Quantity = 1, UnitPrice = 35m, Amount = 35m, AccountId = utilities.Id }
            ]
        };

        context.Bills.AddRange(bill1, bill2, bill3);

        // Invoice journal entries
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = inv1Date,
            Description = "Invoice INV-00001 — Sunrise Cafe", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = inv1Date,
            Lines =
            [
                new JournalEntryLine { AccountId = ar.Id, DebitAmount = 375m, CreditAmount = 0, Memo = "INV-00001" },
                new JournalEntryLine { AccountId = salesRev.Id, DebitAmount = 0, CreditAmount = 375m, Memo = "INV-00001" }
            ]
        });
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = inv2Date,
            Description = "Invoice INV-00002 — Emily's Wedding Planning", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = inv2Date,
            Lines =
            [
                new JournalEntryLine { AccountId = ar.Id, DebitAmount = 850m, CreditAmount = 0, Memo = "INV-00002" },
                new JournalEntryLine { AccountId = salesRev.Id, DebitAmount = 0, CreditAmount = 850m, Memo = "INV-00002" }
            ]
        });
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = inv3Date,
            Description = "Invoice INV-00003 — Downtown Farmers Market", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = inv3Date,
            Lines =
            [
                new JournalEntryLine { AccountId = ar.Id, DebitAmount = 220m, CreditAmount = 0, Memo = "INV-00003" },
                new JournalEntryLine { AccountId = salesRev.Id, DebitAmount = 0, CreditAmount = 220m, Memo = "INV-00003" }
            ]
        });

        // Bill journal entries
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = bill1Date,
            Description = "Bill BILL-00001 — Golden Grain Flour Co.", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = bill1Date,
            Lines =
            [
                new JournalEntryLine { AccountId = cogs.Id, DebitAmount = 340m, CreditAmount = 0, Memo = "BILL-00001" },
                new JournalEntryLine { AccountId = ap.Id, DebitAmount = 0, CreditAmount = 340m, Memo = "BILL-00001" }
            ]
        });
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = bill2Date,
            Description = "Bill BILL-00002 — Dairy Fresh Supplies", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = bill2Date,
            Lines =
            [
                new JournalEntryLine { AccountId = cogs.Id, DebitAmount = 185m, CreditAmount = 0, Memo = "BILL-00002" },
                new JournalEntryLine { AccountId = ap.Id, DebitAmount = 0, CreditAmount = 185m, Memo = "BILL-00002" }
            ]
        });
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = bill3Date,
            Description = "Bill BILL-00003 — City Utilities Inc.", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = bill3Date,
            Lines =
            [
                new JournalEntryLine { AccountId = utilities.Id, DebitAmount = 210m, CreditAmount = 0, Memo = "BILL-00003" },
                new JournalEntryLine { AccountId = ap.Id, DebitAmount = 0, CreditAmount = 210m, Memo = "BILL-00003" }
            ]
        });

        // Save invoices & bills so their IDs are generated
        await context.SaveChangesAsync();

        // ── Stage 3: Payments (now inv/bill IDs are populated) ───────────────

        var pay1Date = inv1Date.AddDays(20);
        context.Payments.Add(new Payment
        {
            TenantId = tenantId, PaymentNumber = "PAY-00001", PaymentDate = pay1Date,
            Amount = 375m, PaymentMethod = PaymentMethod.BankTransfer,
            InvoiceId = inv1.Id, DepositAccountId = cash.Id, Reference = "CHK-4521"
        });
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = pay1Date,
            Description = "Payment received — Sunrise Cafe (INV-00001)", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = pay1Date,
            Lines =
            [
                new JournalEntryLine { AccountId = cash.Id, DebitAmount = 375m, CreditAmount = 0, Memo = "Payment INV-00001" },
                new JournalEntryLine { AccountId = ar.Id, DebitAmount = 0, CreditAmount = 375m, Memo = "Payment INV-00001" }
            ]
        });

        context.Payments.Add(new Payment
        {
            TenantId = tenantId, PaymentNumber = "PAY-00002", PaymentDate = inv3Date,
            Amount = 220m, PaymentMethod = PaymentMethod.Cash,
            InvoiceId = inv3.Id, DepositAccountId = cash.Id, Reference = "CASH"
        });
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = inv3Date,
            Description = "Payment received — Farmers Market (INV-00003)", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = inv3Date,
            Lines =
            [
                new JournalEntryLine { AccountId = cash.Id, DebitAmount = 220m, CreditAmount = 0, Memo = "Payment INV-00003" },
                new JournalEntryLine { AccountId = ar.Id, DebitAmount = 0, CreditAmount = 220m, Memo = "Payment INV-00003" }
            ]
        });

        var bill1PayDate = bill1Date.AddDays(25);
        context.Payments.Add(new Payment
        {
            TenantId = tenantId, PaymentNumber = "PAY-00003", PaymentDate = bill1PayDate,
            Amount = 340m, PaymentMethod = PaymentMethod.Check,
            BillId = bill1.Id, DepositAccountId = cash.Id, Reference = "CHK-1089"
        });
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = bill1PayDate,
            Description = "Payment to Golden Grain Flour Co. (BILL-00001)", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = bill1PayDate,
            Lines =
            [
                new JournalEntryLine { AccountId = ap.Id, DebitAmount = 340m, CreditAmount = 0, Memo = "Payment BILL-00001" },
                new JournalEntryLine { AccountId = cash.Id, DebitAmount = 0, CreditAmount = 340m, Memo = "Payment BILL-00001" }
            ]
        });

        context.Payments.Add(new Payment
        {
            TenantId = tenantId, PaymentNumber = "PAY-00004", PaymentDate = bill3Date,
            Amount = 210m, PaymentMethod = PaymentMethod.BankTransfer,
            BillId = bill3.Id, DepositAccountId = cash.Id, Reference = "ACH-9902"
        });
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = bill3Date,
            Description = "Payment to City Utilities (BILL-00003)", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = bill3Date,
            Lines =
            [
                new JournalEntryLine { AccountId = ap.Id, DebitAmount = 210m, CreditAmount = 0, Memo = "Payment BILL-00003" },
                new JournalEntryLine { AccountId = cash.Id, DebitAmount = 0, CreditAmount = 210m, Memo = "Payment BILL-00003" }
            ]
        });

        // ── Stage 4: Manual journal entries ──────────────────────────────────

        var rentDate = today.AddDays(-28);
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = rentDate,
            Description = "Monthly shop rent — February 2026", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = rentDate,
            Reference = "LEASE-2026-02",
            Lines =
            [
                new JournalEntryLine { AccountId = rent.Id, DebitAmount = 1200m, CreditAmount = 0, Memo = "Shop rent" },
                new JournalEntryLine { AccountId = cash.Id, DebitAmount = 0, CreditAmount = 1200m, Memo = "Shop rent" }
            ]
        });

        var deprDate = today.AddDays(-28);
        context.JournalEntries.Add(new JournalEntry
        {
            TenantId = tenantId, EntryNumber = NextJE(), EntryDate = deprDate,
            Description = "Monthly depreciation — commercial ovens", Status = TransactionStatus.Posted,
            CreatedBy = "system", PostedBy = "system", PostedAt = deprDate,
            Lines =
            [
                new JournalEntryLine { AccountId = deprecExp.Id, DebitAmount = 150m, CreditAmount = 0, Memo = "Oven depreciation" },
                new JournalEntryLine { AccountId = accumDepr.Id, DebitAmount = 0, CreditAmount = 150m, Memo = "Oven depreciation" }
            ]
        });

        await context.SaveChangesAsync();
        return true;
    }
}
