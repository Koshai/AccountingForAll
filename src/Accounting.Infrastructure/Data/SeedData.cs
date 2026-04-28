using Accounting.Domain.Entities;
using Accounting.Domain.Enums;

namespace Accounting.Infrastructure.Data;

/// <summary>
/// Provides default Chart of Accounts for new tenants.
/// These are the standard accounts every business needs to get started.
/// </summary>
public static class SeedData
{
    public static List<Account> GetDefaultAccounts(Guid tenantId, BusinessType businessType = BusinessType.General)
    {
        var accounts = new List<Account>
        {
            // === ASSETS (things you own) ===
            new() { TenantId = tenantId, AccountNumber = "1000", Name = "Cash", AccountType = AccountType.Asset, IsSystemAccount = true, Description = "Money in your cash register or petty cash" },
            new() { TenantId = tenantId, AccountNumber = "1010", Name = "Checking Account", AccountType = AccountType.Asset, IsSystemAccount = true, Description = "Primary business bank account" },
            new() { TenantId = tenantId, AccountNumber = "1020", Name = "Savings Account", AccountType = AccountType.Asset, Description = "Business savings account" },
            new() { TenantId = tenantId, AccountNumber = "1100", Name = "Accounts Receivable", AccountType = AccountType.Asset, IsSystemAccount = true, Description = "Money customers owe you for goods/services delivered" },
            new() { TenantId = tenantId, AccountNumber = "1200", Name = "Inventory", AccountType = AccountType.Asset, Description = "Products you have in stock to sell" },
            new() { TenantId = tenantId, AccountNumber = "1300", Name = "Prepaid Expenses", AccountType = AccountType.Asset, Description = "Expenses paid in advance (e.g., insurance, rent)" },
            new() { TenantId = tenantId, AccountNumber = "1500", Name = "Equipment", AccountType = AccountType.Asset, Description = "Computers, machinery, furniture" },
            new() { TenantId = tenantId, AccountNumber = "1510", Name = "Accumulated Depreciation", AccountType = AccountType.Asset, Description = "Total depreciation charged on equipment over time" },

            // === LIABILITIES (things you owe) ===
            new() { TenantId = tenantId, AccountNumber = "2000", Name = "Accounts Payable", AccountType = AccountType.Liability, IsSystemAccount = true, Description = "Money you owe to vendors/suppliers" },
            new() { TenantId = tenantId, AccountNumber = "2100", Name = "Credit Card Payable", AccountType = AccountType.Liability, Description = "Outstanding credit card balance" },
            new() { TenantId = tenantId, AccountNumber = "2200", Name = "Sales Tax Payable", AccountType = AccountType.Liability, Description = "Sales tax collected that you need to remit to the government" },
            new() { TenantId = tenantId, AccountNumber = "2300", Name = "Wages Payable", AccountType = AccountType.Liability, Description = "Salaries and wages owed to employees" },
            new() { TenantId = tenantId, AccountNumber = "2500", Name = "Loan Payable", AccountType = AccountType.Liability, Description = "Long-term loans from banks or lenders" },

            // === EQUITY (owner's stake) ===
            new() { TenantId = tenantId, AccountNumber = "3000", Name = "Owner's Equity", AccountType = AccountType.Equity, IsSystemAccount = true, Description = "Owner's investment in the business" },
            new() { TenantId = tenantId, AccountNumber = "3100", Name = "Retained Earnings", AccountType = AccountType.Equity, IsSystemAccount = true, Description = "Accumulated profits kept in the business" },
            new() { TenantId = tenantId, AccountNumber = "3200", Name = "Owner's Draws", AccountType = AccountType.Equity, Description = "Money taken out by the owner for personal use" },

            // === REVENUE (money you earn) ===
            new() { TenantId = tenantId, AccountNumber = "4000", Name = "Sales Revenue", AccountType = AccountType.Revenue, IsSystemAccount = true, Description = "Income from selling products" },
            new() { TenantId = tenantId, AccountNumber = "4100", Name = "Service Revenue", AccountType = AccountType.Revenue, IsSystemAccount = true, Description = "Income from providing services" },
            new() { TenantId = tenantId, AccountNumber = "4200", Name = "Interest Income", AccountType = AccountType.Revenue, Description = "Interest earned on bank accounts or investments" },
            new() { TenantId = tenantId, AccountNumber = "4900", Name = "Other Income", AccountType = AccountType.Revenue, Description = "Miscellaneous income not from main business activities" },

            // === EXPENSES (money you spend) ===
            new() { TenantId = tenantId, AccountNumber = "5000", Name = "Cost of Goods Sold", AccountType = AccountType.Expense, Description = "Direct cost of products sold (materials, manufacturing)" },
            new() { TenantId = tenantId, AccountNumber = "6000", Name = "Rent Expense", AccountType = AccountType.Expense, Description = "Office or shop rent" },
            new() { TenantId = tenantId, AccountNumber = "6100", Name = "Utilities Expense", AccountType = AccountType.Expense, Description = "Electricity, water, internet, phone" },
            new() { TenantId = tenantId, AccountNumber = "6200", Name = "Salaries & Wages", AccountType = AccountType.Expense, Description = "Employee compensation" },
            new() { TenantId = tenantId, AccountNumber = "6300", Name = "Office Supplies", AccountType = AccountType.Expense, Description = "Paper, pens, printer ink, etc." },
            new() { TenantId = tenantId, AccountNumber = "6400", Name = "Insurance Expense", AccountType = AccountType.Expense, Description = "Business insurance premiums" },
            new() { TenantId = tenantId, AccountNumber = "6500", Name = "Marketing & Advertising", AccountType = AccountType.Expense, Description = "Ads, promotions, social media marketing" },
            new() { TenantId = tenantId, AccountNumber = "6600", Name = "Travel & Meals", AccountType = AccountType.Expense, Description = "Business travel, client meals" },
            new() { TenantId = tenantId, AccountNumber = "6700", Name = "Professional Fees", AccountType = AccountType.Expense, Description = "Lawyer, accountant, consultant fees" },
            new() { TenantId = tenantId, AccountNumber = "6800", Name = "Depreciation Expense", AccountType = AccountType.Expense, Description = "Spreading the cost of equipment over its useful life" },
            new() { TenantId = tenantId, AccountNumber = "6900", Name = "Bank Fees & Charges", AccountType = AccountType.Expense, Description = "Bank service charges, transaction fees" },
            new() { TenantId = tenantId, AccountNumber = "7000", Name = "Interest Expense", AccountType = AccountType.Expense, Description = "Interest paid on loans or credit" },
            new() { TenantId = tenantId, AccountNumber = "7900", Name = "Miscellaneous Expense", AccountType = AccountType.Expense, Description = "Other expenses that don't fit elsewhere" },
        };

        accounts.AddRange(GetBusinessSpecificAccounts(tenantId, businessType));
        return accounts
            .GroupBy(a => a.AccountNumber, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private static IEnumerable<Account> GetBusinessSpecificAccounts(Guid tenantId, BusinessType businessType) => businessType switch
    {
        BusinessType.ServiceBusiness =>
        [
            new() { TenantId = tenantId, AccountNumber = "4110", Name = "Project Revenue", AccountType = AccountType.Revenue, Description = "Income from project-based services" },
            new() { TenantId = tenantId, AccountNumber = "4120", Name = "Maintenance Revenue", AccountType = AccountType.Revenue, Description = "Recurring support and maintenance income" }
        ],
        BusinessType.RetailStore =>
        [
            new() { TenantId = tenantId, AccountNumber = "1210", Name = "Inventory - Finished Goods", AccountType = AccountType.Asset, Description = "Retail items ready for sale" },
            new() { TenantId = tenantId, AccountNumber = "5010", Name = "Inventory Shrinkage", AccountType = AccountType.Expense, Description = "Lost, damaged, or missing inventory write-offs" },
            new() { TenantId = tenantId, AccountNumber = "4130", Name = "Point of Sale Revenue", AccountType = AccountType.Revenue, Description = "In-store sales revenue" }
        ],
        BusinessType.RestaurantCafe =>
        [
            new() { TenantId = tenantId, AccountNumber = "4140", Name = "Food Sales", AccountType = AccountType.Revenue, Description = "Revenue from food items" },
            new() { TenantId = tenantId, AccountNumber = "4150", Name = "Beverage Sales", AccountType = AccountType.Revenue, Description = "Revenue from beverage items" },
            new() { TenantId = tenantId, AccountNumber = "5020", Name = "Cost of Food", AccountType = AccountType.Expense, Description = "Ingredient costs used in food preparation" }
        ],
        BusinessType.FreelancerConsultant =>
        [
            new() { TenantId = tenantId, AccountNumber = "4160", Name = "Consulting Income", AccountType = AccountType.Revenue, Description = "Income from consulting engagements" },
            new() { TenantId = tenantId, AccountNumber = "5030", Name = "Software Subscriptions", AccountType = AccountType.Expense, Description = "Tools and software used for client work" }
        ],
        BusinessType.NonProfit =>
        [
            new() { TenantId = tenantId, AccountNumber = "4170", Name = "Donation Income", AccountType = AccountType.Revenue, Description = "Individual and corporate donations" },
            new() { TenantId = tenantId, AccountNumber = "4180", Name = "Grant Income", AccountType = AccountType.Revenue, Description = "Funding received from grants" },
            new() { TenantId = tenantId, AccountNumber = "5040", Name = "Program Expenses", AccountType = AccountType.Expense, Description = "Expenses directly tied to nonprofit programs" }
        ],
        BusinessType.Ecommerce =>
        [
            new() { TenantId = tenantId, AccountNumber = "1220", Name = "Inventory - Online", AccountType = AccountType.Asset, Description = "Inventory available for online orders" },
            new() { TenantId = tenantId, AccountNumber = "4190", Name = "Online Store Revenue", AccountType = AccountType.Revenue, Description = "Revenue from online storefront sales" },
            new() { TenantId = tenantId, AccountNumber = "5050", Name = "Shipping & Fulfillment", AccountType = AccountType.Expense, Description = "Packaging, shipping, and fulfillment costs" }
        ],
        _ => []
    };
}
