using Accounting.Application.Interfaces;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Accounting.Infrastructure.Services;

public class RecurringSchedulerService : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RecurringSchedulerService> _logger;

    public RecurringSchedulerService(
        IServiceScopeFactory scopeFactory,
        ILogger<RecurringSchedulerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessDueTemplatesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Recurring scheduler cycle failed.");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task ProcessDueTemplatesAsync(CancellationToken ct)
    {
        List<(int TemplateId, Guid TenantId)> dueTemplates;
        using (var scope = _scopeFactory.CreateScope())
        {
            var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await using var db = await dbFactory.CreateDbContextAsync(ct);

            dueTemplates = await db.RecurringTemplates
                .IgnoreQueryFilters()
                .Where(t => t.Status == Domain.Enums.RecurringStatus.Active && t.NextRunAt <= DateTime.UtcNow)
                .Select(t => new ValueTuple<int, Guid>(t.Id, t.TenantId))
                .ToListAsync(ct);
        }

        foreach (var due in dueTemplates)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var tenantService = scope.ServiceProvider.GetRequiredService<ITenantService>();
                tenantService.SetCurrentTenantId(due.TenantId);

                var recurringService = scope.ServiceProvider.GetRequiredService<IRecurringTransactionService>();
                await recurringService.ProcessDueTemplateAsync(due.TemplateId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Recurring scheduler failed for template id {TemplateId} tenant {TenantId}",
                    due.TemplateId, due.TenantId);
            }
        }
    }
}
