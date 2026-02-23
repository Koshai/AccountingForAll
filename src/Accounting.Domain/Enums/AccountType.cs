namespace Accounting.Domain.Enums;

/// <summary>
/// The five fundamental account types in accounting.
/// Assets = Liabilities + Equity is the core equation.
/// Revenue and Expenses feed into Equity via Retained Earnings.
/// </summary>
public enum AccountType
{
    Asset = 1,
    Liability = 2,
    Equity = 3,
    Revenue = 4,
    Expense = 5
}
