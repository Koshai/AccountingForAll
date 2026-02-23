using Accounting.Domain.Entities;
using Accounting.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace Accounting.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public TenantRole Role { get; set; } = TenantRole.Member;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
