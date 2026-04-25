using Accounting.Application.DTOs;
using Accounting.Application.Interfaces;
using Accounting.Infrastructure.Identity;
using Accounting.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Accounting.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/pdfs")]
public class PdfExportsController : ControllerBase
{
    private readonly IAccountingPdfService _pdfService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantService _tenantService;
    private readonly ILogger<PdfExportsController> _logger;

    public PdfExportsController(
        IAccountingPdfService pdfService,
        UserManager<ApplicationUser> userManager,
        ITenantService tenantService,
        ILogger<PdfExportsController> logger)
    {
        _pdfService = pdfService;
        _userManager = userManager;
        _tenantService = tenantService;
        _logger = logger;
    }

    [HttpGet("reports/profit-loss")]
    public async Task<IActionResult> ProfitLoss([FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] bool includeSampleData = false, CancellationToken ct = default)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        var utcFrom = DateTimeUtcHelper.EnsureUtc(from);
        var utcTo = DateTimeUtcHelper.EnsureUtc(to);
        if (utcTo < utcFrom)
            return BadRequest("'To' date must be on or after 'from' date.");
        return await ExecuteAsync(() => _pdfService.GenerateProfitLossPdfAsync(utcFrom, utcTo, includeSampleData, ct));
    }

    [HttpGet("reports/balance-sheet")]
    public async Task<IActionResult> BalanceSheet([FromQuery] DateTime asOf, [FromQuery] bool includeSampleData = false, CancellationToken ct = default)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        var utcAsOf = DateTimeUtcHelper.EnsureUtc(asOf);
        return await ExecuteAsync(() => _pdfService.GenerateBalanceSheetPdfAsync(utcAsOf, includeSampleData, ct));
    }

    [HttpGet("reports/general-ledger")]
    public async Task<IActionResult> GeneralLedger([FromQuery] int accountId, [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] bool includeSampleData = false, CancellationToken ct = default)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        var utcFrom = DateTimeUtcHelper.EnsureUtc(from);
        var utcTo = DateTimeUtcHelper.EnsureUtc(to);
        if (utcTo < utcFrom)
            return BadRequest("'To' date must be on or after 'from' date.");
        return await ExecuteAsync(() => _pdfService.GenerateGeneralLedgerPdfAsync(accountId, utcFrom, utcTo, includeSampleData, ct));
    }

    [HttpGet("reports/trial-balance")]
    public async Task<IActionResult> TrialBalance([FromQuery] DateTime asOf, [FromQuery] bool includeSampleData = false, CancellationToken ct = default)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        return await ExecuteAsync(() => _pdfService.GenerateTrialBalancePdfAsync(DateTimeUtcHelper.EnsureUtc(asOf), includeSampleData, ct));
    }

    [HttpGet("reports/ar-aging")]
    public async Task<IActionResult> ArAging([FromQuery] DateTime asOf, [FromQuery] bool includeSampleData = false, CancellationToken ct = default)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        return await ExecuteAsync(() => _pdfService.GenerateAccountsReceivableAgingPdfAsync(DateTimeUtcHelper.EnsureUtc(asOf), includeSampleData, ct));
    }

    [HttpGet("reports/ap-aging")]
    public async Task<IActionResult> ApAging([FromQuery] DateTime asOf, [FromQuery] bool includeSampleData = false, CancellationToken ct = default)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        return await ExecuteAsync(() => _pdfService.GenerateAccountsPayableAgingPdfAsync(DateTimeUtcHelper.EnsureUtc(asOf), includeSampleData, ct));
    }

    [HttpGet("bills/{id:int}")]
    public async Task<IActionResult> Bill(int id, CancellationToken ct)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        return await ExecuteAsync(() => _pdfService.GenerateBillPdfAsync(id, ct));
    }

    [HttpGet("journal-entries/{id:int}")]
    public async Task<IActionResult> JournalEntry(int id, CancellationToken ct)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        return await ExecuteAsync(() => _pdfService.GenerateJournalEntryPdfAsync(id, ct));
    }

    [HttpGet("customers/{customerId:int}/statement")]
    public async Task<IActionResult> CustomerStatement(int customerId, [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] bool includeSampleData = false, CancellationToken ct = default)
    {
        if (!await SetTenantContextAsync())
            return Unauthorized();

        var utcFrom = DateTimeUtcHelper.EnsureUtc(from);
        var utcTo = DateTimeUtcHelper.EnsureUtc(to);
        if (utcTo < utcFrom)
            return BadRequest("'To' date must be on or after 'from' date.");
        return await ExecuteAsync(() => _pdfService.GenerateCustomerStatementPdfAsync(customerId, utcFrom, utcTo, includeSampleData, ct));
    }

    private async Task<bool> SetTenantContextAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return false;

        _tenantService.SetCurrentTenantId(user.TenantId);
        _tenantService.SetCurrentTenantRole(user.Role);
        return true;
    }

    private async Task<IActionResult> ExecuteAsync(Func<Task<InvoicePdfResultDto>> action)
    {
        try
        {
            var result = await action();
            return File(result.Content, result.ContentType, result.FileName);
        }
        catch (KeyNotFoundException ex)
        {
            _logger.LogWarning(ex, "PDF export not found");
            return NotFound("The requested record was not found. Verify the selected item and try again.");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "PDF export validation failure");
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected PDF export failure");
            return StatusCode(StatusCodes.Status500InternalServerError, "Could not generate PDF right now. Please try again.");
        }
    }

}
