using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Infrastructure.Services;

public class CustomerService : ICustomerService
{
    private const string SampleMarker = "[SampleData:SweetCrumbs]";
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantService _tenantService;

    public CustomerService(IDbContextFactory<AppDbContext> dbFactory, ITenantService tenantService)
    {
        _dbFactory = dbFactory;
        _tenantService = tenantService;
    }

    public async Task<List<CustomerDto>> GetAllCustomersAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var customers = await db.Customers
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

        var outstandingBalances = await db.Invoices
            .Where(i => i.Status != InvoiceStatus.Voided && i.Status != InvoiceStatus.Paid)
            .GroupBy(i => i.CustomerId)
            .Select(g => new { CustomerId = g.Key, Balance = g.Sum(i => i.TotalAmount - i.AmountPaid) })
            .ToListAsync(ct);

        var balanceMap = outstandingBalances.ToDictionary(x => x.CustomerId, x => x.Balance);

        return customers.Select(c => MapToDto(c, balanceMap.GetValueOrDefault(c.Id, 0m))).ToList();
    }

    public async Task<CustomerDto?> GetCustomerByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var customer = await db.Customers.FindAsync([id], ct);
        if (customer is null) return null;

        var outstanding = await db.Invoices
            .Where(i => i.CustomerId == id && i.Status != InvoiceStatus.Voided && i.Status != InvoiceStatus.Paid)
            .SumAsync(i => i.TotalAmount - i.AmountPaid, ct);

        return MapToDto(customer, outstanding);
    }

    public async Task<CustomerDto> CreateCustomerAsync(CreateCustomerDto dto, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var customer = new Customer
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

        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);

        return MapToDto(customer, 0m);
    }

    public async Task<CustomerDto> UpdateCustomerAsync(int id, CreateCustomerDto dto, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var customer = await db.Customers.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Customer with id {id} not found.");

        customer.Name = dto.Name;
        customer.Email = dto.Email;
        customer.Phone = dto.Phone;
        customer.Address = dto.Address;
        customer.City = dto.City;
        customer.State = dto.State;
        customer.ZipCode = dto.ZipCode;
        customer.Country = dto.Country;
        customer.PaymentTermDays = dto.PaymentTermDays;

        await db.SaveChangesAsync(ct);

        var outstanding = await db.Invoices
            .Where(i => i.CustomerId == id && i.Status != InvoiceStatus.Voided && i.Status != InvoiceStatus.Paid)
            .SumAsync(i => i.TotalAmount - i.AmountPaid, ct);

        return MapToDto(customer, outstanding);
    }

    public async Task ToggleCustomerActiveAsync(int id, CancellationToken ct = default)
    {
        _tenantService.EnsureCanMutate();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var customer = await db.Customers.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Customer with id {id} not found.");

        customer.IsActive = !customer.IsActive;
        await db.SaveChangesAsync(ct);
    }

    private static CustomerDto MapToDto(Customer customer, decimal outstandingBalance) => new()
    {
        Id = customer.Id,
        Name = customer.Name,
        Email = customer.Email,
        Phone = customer.Phone,
        Address = customer.Address,
        City = customer.City,
        State = customer.State,
        ZipCode = customer.ZipCode,
        Country = customer.Country,
        PaymentTermDays = customer.PaymentTermDays,
        OutstandingBalance = outstandingBalance,
        IsActive = customer.IsActive,
        IsSampleData = (customer.Notes ?? string.Empty).Contains(SampleMarker, StringComparison.OrdinalIgnoreCase)
    };
}
