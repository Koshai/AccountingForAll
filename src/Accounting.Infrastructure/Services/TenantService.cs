using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public interface ITenantService
{
    Guid GetCurrentTenantId();
    void SetCurrentTenantId(Guid tenantId);
    TenantRole GetCurrentTenantRole();
    void SetCurrentTenantRole(TenantRole role);
    void EnsureCanMutate();
    Task<Tenant> CreateTenantAsync(
        string companyName,
        TenantType tenantType = TenantType.Company,
        string currency = "USD",
        BusinessType businessType = BusinessType.General);
}

public class TenantService : ITenantService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private Guid _currentTenantId;
    private TenantRole _currentTenantRole = TenantRole.Member;

    public TenantService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public Guid GetCurrentTenantId() => _currentTenantId;

    public void SetCurrentTenantId(Guid tenantId)
    {
        _currentTenantId = tenantId;
    }

    public TenantRole GetCurrentTenantRole() => _currentTenantRole;

    public void SetCurrentTenantRole(TenantRole role)
    {
        _currentTenantRole = role;
    }

    public void EnsureCanMutate()
    {
        if (_currentTenantRole == TenantRole.Viewer)
            throw new InvalidOperationException("Your role is Viewer. Ask an admin or owner to grant edit access.");
    }

    public async Task<Tenant> CreateTenantAsync(
        string companyName,
        TenantType tenantType = TenantType.Company,
        string currency = "USD",
        BusinessType businessType = BusinessType.General)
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

        var defaultAccounts = SeedData.GetDefaultAccounts(tenant.Id, businessType);
        db.Accounts.AddRange(defaultAccounts);
        await db.SaveChangesAsync();

        return tenant;
    }
}
