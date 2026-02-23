using Accounting.Domain.Common;
using Accounting.Domain.Enums;

namespace Accounting.Domain.Entities;

/// <summary>
/// Represents a single account in the Chart of Accounts.
/// Each account belongs to one of five types: Asset, Liability, Equity, Revenue, Expense.
/// Accounts can be hierarchical (sub-accounts via ParentAccountId).
/// </summary>
public class Account : TenantEntity
{
    public string AccountNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AccountType AccountType { get; set; }
    public int? ParentAccountId { get; set; }
    public Account? ParentAccount { get; set; }
    public decimal OpeningBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsSystemAccount { get; set; }

    public ICollection<Account> SubAccounts { get; set; } = [];
    public ICollection<JournalEntryLine> JournalEntryLines { get; set; } = [];

    /// <summary>
    /// In double-entry accounting, some account types increase with debits (Assets, Expenses)
    /// and others increase with credits (Liabilities, Equity, Revenue).
    /// </summary>
    public bool IncreasedByDebit => AccountType is AccountType.Asset or AccountType.Expense;
}
