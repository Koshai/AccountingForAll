using Accounting.Application.DTOs;
using Accounting.Domain.Enums;

namespace Accounting.Application.Interfaces;

public interface IChartOfAccountsService
{
    Task<List<AccountDto>> GetAllAccountsAsync(CancellationToken ct = default);
    Task<List<AccountDto>> GetAccountsByTypeAsync(AccountType type, CancellationToken ct = default);
    Task<AccountDto?> GetAccountByIdAsync(int id, CancellationToken ct = default);
    Task<AccountDto> CreateAccountAsync(CreateAccountDto dto, CancellationToken ct = default);
    Task<AccountDto> UpdateAccountAsync(UpdateAccountDto dto, CancellationToken ct = default);
    Task ToggleAccountActiveAsync(int id, CancellationToken ct = default);
    Task<decimal> GetAccountBalanceAsync(int accountId, DateTime? asOfDate = null, CancellationToken ct = default);
}
