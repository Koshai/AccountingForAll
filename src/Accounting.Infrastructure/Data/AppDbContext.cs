using Accounting.Domain.Entities;
using Accounting.Infrastructure.Identity;
using Accounting.Infrastructure.Services;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    private readonly ITenantService _tenantService;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantService tenantService)
        : base(options)
    {
        _tenantService = tenantService;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillLine> BillLines => Set<BillLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();
    public DbSet<RecurringTemplate> RecurringTemplates => Set<RecurringTemplate>();
    public DbSet<Budget> Budgets => Set<Budget>();

    private Guid CurrentTenantId => _tenantService.GetCurrentTenantId();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Reference a DbContext property so EF Core re-evaluates on every query
        builder.Entity<Account>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<JournalEntry>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<Customer>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<Vendor>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<Invoice>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<Bill>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<Payment>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<FiscalPeriod>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<RecurringTemplate>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        builder.Entity<Budget>().HasQueryFilter(e => e.TenantId == CurrentTenantId);

        // --- Tenant ---
        builder.Entity<Tenant>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.CompanyName).HasMaxLength(200).IsRequired();
            e.Property(t => t.Currency).HasMaxLength(3).HasDefaultValue("USD");
        });

        // --- ApplicationUser -> Tenant ---
        builder.Entity<ApplicationUser>(e =>
        {
            e.HasOne(u => u.Tenant)
                .WithMany()
                .HasForeignKey(u => u.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // --- Account (Chart of Accounts) ---
        builder.Entity<Account>(e =>
        {
            e.HasIndex(a => new { a.TenantId, a.AccountNumber }).IsUnique();
            e.Property(a => a.AccountNumber).HasMaxLength(20).IsRequired();
            e.Property(a => a.Name).HasMaxLength(200).IsRequired();
            e.Property(a => a.Description).HasMaxLength(500);
            e.Property(a => a.OpeningBalance).HasPrecision(18, 2);
            e.HasOne(a => a.ParentAccount)
                .WithMany(a => a.SubAccounts)
                .HasForeignKey(a => a.ParentAccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // --- Journal Entry ---
        builder.Entity<JournalEntry>(e =>
        {
            e.HasIndex(j => new { j.TenantId, j.EntryNumber }).IsUnique();
            e.Property(j => j.EntryNumber).HasMaxLength(20).IsRequired();
            e.Property(j => j.Description).HasMaxLength(500);
            e.Property(j => j.Reference).HasMaxLength(100);
        });

        // --- Journal Entry Line ---
        builder.Entity<JournalEntryLine>(e =>
        {
            e.Property(l => l.DebitAmount).HasPrecision(18, 2);
            e.Property(l => l.CreditAmount).HasPrecision(18, 2);
            e.Property(l => l.Memo).HasMaxLength(300);
            e.HasOne(l => l.JournalEntry)
                .WithMany(j => j.Lines)
                .HasForeignKey(l => l.JournalEntryId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Account)
                .WithMany(a => a.JournalEntryLines)
                .HasForeignKey(l => l.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // --- Customer ---
        builder.Entity<Customer>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(200).IsRequired();
            e.Property(c => c.Email).HasMaxLength(200);
        });

        // --- Vendor ---
        builder.Entity<Vendor>(e =>
        {
            e.Property(v => v.Name).HasMaxLength(200).IsRequired();
            e.Property(v => v.Email).HasMaxLength(200);
        });

        // --- Invoice ---
        builder.Entity<Invoice>(e =>
        {
            e.HasIndex(i => new { i.TenantId, i.InvoiceNumber }).IsUnique();
            e.Property(i => i.InvoiceNumber).HasMaxLength(20).IsRequired();
            e.Property(i => i.LastEmailRecipient).HasMaxLength(200);
            e.Property(i => i.LastEmailStatus).HasMaxLength(20);
            e.Property(i => i.LastEmailError).HasMaxLength(1000);
            e.Property(i => i.SubTotal).HasPrecision(18, 2);
            e.Property(i => i.TaxRate).HasPrecision(5, 2);
            e.Property(i => i.TaxAmount).HasPrecision(18, 2);
            e.Property(i => i.DiscountAmount).HasPrecision(18, 2);
            e.Property(i => i.TotalAmount).HasPrecision(18, 2);
            e.Property(i => i.AmountPaid).HasPrecision(18, 2);
            e.HasOne(i => i.Customer)
                .WithMany(c => c.Invoices)
                .HasForeignKey(i => i.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // --- Invoice Line ---
        builder.Entity<InvoiceLine>(e =>
        {
            e.Property(l => l.Description).HasMaxLength(500).IsRequired();
            e.Property(l => l.Quantity).HasPrecision(18, 4);
            e.Property(l => l.UnitPrice).HasPrecision(18, 2);
            e.Property(l => l.Amount).HasPrecision(18, 2);
            e.HasOne(l => l.Invoice)
                .WithMany(i => i.Lines)
                .HasForeignKey(l => l.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // --- Bill ---
        builder.Entity<Bill>(e =>
        {
            e.HasIndex(b => new { b.TenantId, b.BillNumber }).IsUnique();
            e.Property(b => b.BillNumber).HasMaxLength(50).IsRequired();
            e.Property(b => b.SubTotal).HasPrecision(18, 2);
            e.Property(b => b.TaxRate).HasPrecision(5, 2);
            e.Property(b => b.TaxAmount).HasPrecision(18, 2);
            e.Property(b => b.TotalAmount).HasPrecision(18, 2);
            e.Property(b => b.AmountPaid).HasPrecision(18, 2);
            e.HasOne(b => b.Vendor)
                .WithMany(v => v.Bills)
                .HasForeignKey(b => b.VendorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // --- Bill Line ---
        builder.Entity<BillLine>(e =>
        {
            e.Property(l => l.Description).HasMaxLength(500).IsRequired();
            e.Property(l => l.Quantity).HasPrecision(18, 4);
            e.Property(l => l.UnitPrice).HasPrecision(18, 2);
            e.Property(l => l.Amount).HasPrecision(18, 2);
            e.HasOne(l => l.Bill)
                .WithMany(b => b.Lines)
                .HasForeignKey(l => l.BillId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // --- Payment ---
        builder.Entity<Payment>(e =>
        {
            e.HasIndex(p => new { p.TenantId, p.PaymentNumber }).IsUnique();
            e.Property(p => p.PaymentNumber).HasMaxLength(20).IsRequired();
            e.Property(p => p.Amount).HasPrecision(18, 2);
        });

        // --- Fiscal Period ---
        builder.Entity<FiscalPeriod>(e =>
        {
            e.HasIndex(f => new { f.TenantId, f.FiscalYear, f.PeriodNumber }).IsUnique();
            e.Property(f => f.Name).HasMaxLength(50).IsRequired();
        });

        // --- Recurring Template ---
        builder.Entity<RecurringTemplate>(e =>
        {
            e.Property(r => r.Name).HasMaxLength(200).IsRequired();
            e.Property(r => r.PayloadJson).HasColumnType("text").IsRequired();
            e.Property(r => r.LastError).HasMaxLength(1000);
            e.Property(r => r.CreatedBy).HasMaxLength(200);
            e.HasIndex(r => new { r.TenantId, r.Status, r.NextRunAt });
        });

        // --- Budget ---
        builder.Entity<Budget>(e =>
        {
            e.Property(b => b.Amount).HasPrecision(18, 2);
            e.Property(b => b.Notes).HasMaxLength(500);
            e.Property(b => b.CreatedBy).HasMaxLength(200);
            e.HasIndex(b => new { b.TenantId, b.AccountId, b.PeriodStart, b.PeriodEnd }).IsUnique();
            e.HasOne(b => b.Account)
                .WithMany()
                .HasForeignKey(b => b.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var entry in ChangeTracker.Entries<Domain.Common.BaseEntity>())
        {
            if (entry.State == EntityState.Modified)
                entry.Entity.UpdatedAt = DateTime.UtcNow;
        }

        foreach (var entry in ChangeTracker.Entries<Domain.Common.TenantEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty)
                entry.Entity.TenantId = _tenantService.GetCurrentTenantId();
        }

        NormalizeDateTimesToUtc();

        return base.SaveChangesAsync(ct);
    }

    private void NormalizeDateTimesToUtc()
    {
        foreach (var entry in ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            foreach (var prop in entry.Properties)
            {
                if (prop.CurrentValue is DateTime dt && dt.Kind != DateTimeKind.Utc)
                {
                    prop.CurrentValue = dt.Kind == DateTimeKind.Local
                        ? dt.ToUniversalTime()
                        : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
                }
            }
        }
    }
}
