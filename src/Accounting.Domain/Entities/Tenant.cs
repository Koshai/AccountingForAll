using Accounting.Domain.Enums;

namespace Accounting.Domain.Entities;

public class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CompanyName { get; set; } = string.Empty;
    public TenantType TenantType { get; set; } = TenantType.Company;
    public string Currency { get; set; } = "USD";
    public int FiscalYearStartMonth { get; set; } = 1;
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? TaxId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;

    public ICollection<Account> Accounts { get; set; } = [];
    public ICollection<JournalEntry> JournalEntries { get; set; } = [];
    public ICollection<Customer> Customers { get; set; } = [];
    public ICollection<Vendor> Vendors { get; set; } = [];
    public ICollection<Invoice> Invoices { get; set; } = [];
    public ICollection<Bill> Bills { get; set; } = [];
}
