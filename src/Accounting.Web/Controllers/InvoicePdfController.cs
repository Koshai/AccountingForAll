using Accounting.Application.Interfaces;
using Accounting.Infrastructure.Identity;
using Accounting.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Accounting.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/invoices")]
public class InvoicePdfController : ControllerBase
{
    private readonly IInvoicePdfService _invoicePdfService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantService _tenantService;

    public InvoicePdfController(
        IInvoicePdfService invoicePdfService,
        UserManager<ApplicationUser> userManager,
        ITenantService tenantService)
    {
        _invoicePdfService = invoicePdfService;
        _userManager = userManager;
        _tenantService = tenantService;
    }

    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> DownloadInvoicePdf(int id, CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();

        _tenantService.SetCurrentTenantId(user.TenantId);
        _tenantService.SetCurrentTenantRole(user.Role);

        try
        {
            var result = await _invoicePdfService.GenerateInvoicePdfAsync(id, ct);
            return File(result.Content, result.ContentType, result.FileName);
        }
        catch (KeyNotFoundException)
        {
            return NotFound("Invoice not found.");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
