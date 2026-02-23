using Accounting.Application.DTOs;

namespace Accounting.Application.Interfaces;

public interface ICustomerService
{
    Task<List<CustomerDto>> GetAllCustomersAsync(CancellationToken ct = default);
    Task<CustomerDto?> GetCustomerByIdAsync(int id, CancellationToken ct = default);
    Task<CustomerDto> CreateCustomerAsync(CreateCustomerDto dto, CancellationToken ct = default);
    Task<CustomerDto> UpdateCustomerAsync(int id, CreateCustomerDto dto, CancellationToken ct = default);
    Task ToggleCustomerActiveAsync(int id, CancellationToken ct = default);
}

public interface IVendorService
{
    Task<List<VendorDto>> GetAllVendorsAsync(CancellationToken ct = default);
    Task<VendorDto?> GetVendorByIdAsync(int id, CancellationToken ct = default);
    Task<VendorDto> CreateVendorAsync(CreateVendorDto dto, CancellationToken ct = default);
    Task<VendorDto> UpdateVendorAsync(int id, CreateVendorDto dto, CancellationToken ct = default);
    Task ToggleVendorActiveAsync(int id, CancellationToken ct = default);
}
