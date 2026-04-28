using System.Security.Claims;
using Accounting.Domain.Enums;
using Accounting.Infrastructure.Identity;
using Accounting.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Accounting.Web.Controllers;

[Route("auth")]
public class AuthController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ITenantService _tenantService;
    private readonly IAuthenticationSchemeProvider _schemeProvider;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ITenantService tenantService,
        IAuthenticationSchemeProvider schemeProvider)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tenantService = tenantService;
        _schemeProvider = schemeProvider;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromForm] string email,
        [FromForm] string password,
        [FromForm] bool rememberMe = false)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
            return Redirect("/login?error=Invalid+email+or+password");

        if (!user.IsActive)
            return Redirect("/login?error=Account+is+disabled");

        var result = await _signInManager.PasswordSignInAsync(user, password, rememberMe, lockoutOnFailure: false);
        if (!result.Succeeded)
            return Redirect("/login?error=Invalid+email+or+password");

        return Redirect("/dashboard");
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromForm] string fullName,
        [FromForm] string email,
        [FromForm] string password,
        [FromForm] string companyName,
        [FromForm] string tenantType,
        [FromForm] string businessType)
    {
        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
            return Redirect("/register?error=An+account+with+this+email+already+exists");

        var parsedType = Enum.TryParse<TenantType>(tenantType, out var tt) ? tt : TenantType.Company;
        var parsedBusinessType = Enum.TryParse<BusinessType>(businessType, out var bt) ? bt : BusinessType.General;
        var tenant = await _tenantService.CreateTenantAsync(companyName, parsedType, "USD", parsedBusinessType);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            TenantId = tenant.Id,
            Role = TenantRole.Owner
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            var errors = string.Join("+", result.Errors.Select(e => e.Description.Replace(" ", "+")));
            return Redirect($"/register?error={errors}");
        }

        await _signInManager.SignInAsync(user, isPersistent: false);
        return Redirect("/dashboard");
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return Redirect("/");
    }

    [HttpGet("external-login")]
    public async Task<IActionResult> ExternalLogin([FromQuery] string provider, [FromQuery] string? returnUrl = null)
    {
        var configured = (await _schemeProvider.GetAllSchemesAsync())
            .Any(s => string.Equals(s.Name, provider, StringComparison.OrdinalIgnoreCase));

        if (!configured)
            return Redirect($"/login?error={Uri.EscapeDataString($"{provider} login is not configured yet.")}");

        var redirectUrl = Url.Action(nameof(ExternalCallback), "Auth", new { returnUrl });
        var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    [HttpGet("external-callback")]
    public async Task<IActionResult> ExternalCallback([FromQuery] string? returnUrl = null)
    {
        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info is null)
            return Redirect("/login?error=External+login+failed");

        // Try sign in with existing external login
        var signInResult = await _signInManager.ExternalLoginSignInAsync(
            info.LoginProvider, info.ProviderKey, isPersistent: false);

        if (signInResult.Succeeded)
            return Redirect(returnUrl ?? "/dashboard");

        // User doesn't exist — store external info in a temp cookie and redirect to complete registration
        var email = info.Principal.FindFirstValue(ClaimTypes.Email) ?? "";
        var name = info.Principal.FindFirstValue(ClaimTypes.Name) ?? "";

        return Redirect(
            $"/complete-registration?email={Uri.EscapeDataString(email)}&name={Uri.EscapeDataString(name)}" +
            $"&provider={Uri.EscapeDataString(info.LoginProvider)}&providerKey={Uri.EscapeDataString(info.ProviderKey)}");
    }

    [HttpPost("complete-external-registration")]
    public async Task<IActionResult> CompleteExternalRegistration(
        [FromForm] string fullName,
        [FromForm] string email,
        [FromForm] string companyName,
        [FromForm] string tenantType,
        [FromForm] string businessType,
        [FromForm] string provider,
        [FromForm] string providerKey)
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(providerKey))
            return Redirect("/login?error=External+provider+data+is+missing.+Please+try+Google+sign-in+again.");

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
            return Redirect("/complete-registration?error=An+account+with+this+email+already+exists");

        var parsedType = Enum.TryParse<TenantType>(tenantType, out var tt) ? tt : TenantType.Company;
        var parsedBusinessType = Enum.TryParse<BusinessType>(businessType, out var bt) ? bt : BusinessType.General;
        var tenant = await _tenantService.CreateTenantAsync(companyName, parsedType, "USD", parsedBusinessType);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            TenantId = tenant.Id,
            Role = TenantRole.Owner
        };

        var result = await _userManager.CreateAsync(user);
        if (!result.Succeeded)
        {
            var errors = string.Join("+", result.Errors.Select(e => e.Description.Replace(" ", "+")));
            return Redirect($"/complete-registration?error={errors}");
        }

        await _userManager.AddLoginAsync(user, new UserLoginInfo(provider, providerKey, provider));
        await _signInManager.SignInAsync(user, isPersistent: false);

        return Redirect("/dashboard");
    }
}
