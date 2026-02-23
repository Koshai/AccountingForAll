using Accounting.Domain.Enums;

namespace Accounting.Application.DTOs;

public class AccountDto
{
    public int Id { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AccountType AccountType { get; set; }
    public string AccountTypeName => AccountType.ToString();
    public int? ParentAccountId { get; set; }
    public string? ParentAccountName { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal CurrentBalance { get; set; }
    public bool IsActive { get; set; }
    public bool IsSystemAccount { get; set; }
}

public class CreateAccountDto
{
    public string AccountNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AccountType AccountType { get; set; }
    public int? ParentAccountId { get; set; }
    public decimal OpeningBalance { get; set; }
}

public class UpdateAccountDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}
