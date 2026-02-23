using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public interface ITenantService
{
    Guid GetCurrentTenantId();
    void SetCurrentTenantId(Guid tenantId);
    Task<Tenant> CreateTenantAsync(string companyName, TenantType tenantType = TenantType.Company, string currency = "USD");
}

public class TenantService : ITenantService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private Guid _currentTenantId;

    public TenantService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public Guid GetCurrentTenantId() => _currentTenantId;

    public void SetCurrentTenantId(Guid tenantId)
    {
        _currentTenantId = tenantId;
    }

    public async Task<Tenant> CreateTenantAsync(string companyName, TenantType tenantType = TenantType.Company, string currency = "USD")
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var tenant = new Tenant
        {
            CompanyName = companyName,
            TenantType = tenantType,
            Currency = currency
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();

        var defaultAccounts = SeedData.GetDefaultAccounts(tenant.Id);
        db.Accounts.AddRange(defaultAccounts);
        await db.SaveChangesAsync();

        return tenant;
    }
}
