using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public class VendorService : IVendorService
{
    private const string SampleMarker = "[SampleData:SweetCrumbs]";
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantService _tenantService;

    public VendorService(IDbContextFactory<AppDbContext> dbFactory, ITenantService tenantService)
    {
        _dbFactory = dbFactory;
        _tenantService = tenantService;
    }

    public async Task<List<VendorDto>> GetAllVendorsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var vendors = await db.Vendors
            .OrderBy(v => v.Name)
            .ToListAsync(ct);

        var outstandingBalances = await db.Bills
            .Where(b => b.Status != BillStatus.Voided && b.Status != BillStatus.Paid)
            .GroupBy(b => b.VendorId)
            .Select(g => new { VendorId = g.Key, Balance = g.Sum(b => b.TotalAmount - b.AmountPaid) })
            .ToListAsync(ct);

        var balanceMap = outstandingBalances.ToDictionary(x => x.VendorId, x => x.Balance);

        return vendors.Select(v => MapToDto(v, balanceMap.GetValueOrDefault(v.Id, 0m))).ToList();
    }

    public async Task<VendorDto?> GetVendorByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var vendor = await db.Vendors.FindAsync([id], ct);
        if (vendor is null) return null;

        var outstanding = await db.Bills
            .Where(b => b.VendorId == id && b.Status != BillStatus.Voided && b.Status != BillStatus.Paid)
            .SumAsync(b => b.TotalAmount - b.AmountPaid, ct);

        return MapToDto(vendor, outstanding);
    }

    public async Task<VendorDto> CreateVendorAsync(CreateVendorDto dto, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var vendor = new Vendor
        {
            Name = dto.Name,
            Email = dto.Email,
            Phone = dto.Phone,
            Address = dto.Address,
            City = dto.City,
            State = dto.State,
            ZipCode = dto.ZipCode,
            Country = dto.Country,
            PaymentTermDays = dto.PaymentTermDays,
            IsActive = true
        };

        db.Vendors.Add(vendor);
        await db.SaveChangesAsync(ct);

        return MapToDto(vendor, 0m);
    }

    public async Task<VendorDto> UpdateVendorAsync(int id, CreateVendorDto dto, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var vendor = await db.Vendors.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Vendor with id {id} not found.");

        vendor.Name = dto.Name;
        vendor.Email = dto.Email;
        vendor.Phone = dto.Phone;
        vendor.Address = dto.Address;
        vendor.City = dto.City;
        vendor.State = dto.State;
        vendor.ZipCode = dto.ZipCode;
        vendor.Country = dto.Country;
        vendor.PaymentTermDays = dto.PaymentTermDays;

        await db.SaveChangesAsync(ct);

        var outstanding = await db.Bills
            .Where(b => b.VendorId == id && b.Status != BillStatus.Voided && b.Status != BillStatus.Paid)
            .SumAsync(b => b.TotalAmount - b.AmountPaid, ct);

        return MapToDto(vendor, outstanding);
    }

    public async Task ToggleVendorActiveAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var vendor = await db.Vendors.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Vendor with id {id} not found.");

        vendor.IsActive = !vendor.IsActive;
        await db.SaveChangesAsync(ct);
    }

    private static VendorDto MapToDto(Vendor vendor, decimal outstandingBalance) => new()
    {
        Id = vendor.Id,
        Name = vendor.Name,
        Email = vendor.Email,
        Phone = vendor.Phone,
        Address = vendor.Address,
        City = vendor.City,
        State = vendor.State,
        ZipCode = vendor.ZipCode,
        Country = vendor.Country,
        PaymentTermDays = vendor.PaymentTermDays,
        OutstandingBalance = outstandingBalance,
        IsActive = vendor.IsActive,
        IsSampleData = (vendor.Notes ?? string.Empty).Contains(SampleMarker, StringComparison.OrdinalIgnoreCase)
    };
}
