using Accounting.Application.DTOs;

namespace Accounting.Application.Interfaces;

public interface IBudgetService
{
    Task<List<BudgetDto>> GetBudgetsAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<BudgetDto> UpsertBudgetAsync(CreateBudgetDto dto, string createdBy, CancellationToken ct = default);
    Task DeleteBudgetAsync(int id, CancellationToken ct = default);
    Task<List<BudgetVarianceDto>> GetBudgetVarianceAsync(DateTime from, DateTime to, CancellationToken ct = default);
}
