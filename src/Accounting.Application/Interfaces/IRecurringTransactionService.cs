using Accounting.Application.DTOs;

namespace Accounting.Application.Interfaces;

public interface IRecurringTransactionService
{
    Task<List<RecurringTemplateDto>> GetTemplatesAsync(CancellationToken ct = default);
    Task<RecurringTemplateDto> CreateJournalTemplateAsync(CreateRecurringTemplateDto dto, string createdBy, CancellationToken ct = default);
    Task PauseAsync(int templateId, CancellationToken ct = default);
    Task ResumeAsync(int templateId, CancellationToken ct = default);
    Task DeleteAsync(int templateId, CancellationToken ct = default);
    Task RunNowAsync(int templateId, string executedBy, CancellationToken ct = default);
    Task ProcessDueTemplateAsync(int templateId, CancellationToken ct = default);
    Task<int> TriggerDueForCurrentTenantAsync(CancellationToken ct = default);
    Task<RecurringRunnerStatusDto> GetRunnerStatusForCurrentTenantAsync(CancellationToken ct = default);
}
