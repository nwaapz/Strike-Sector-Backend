using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using StrikeSector.World.Api.Auth;

namespace StrikeSector.World.Api.Pages.Admin;

[AllowAnonymous]
public sealed class LoginModel : PageModel
{
    private readonly AdminOptions _admin;

    public LoginModel(IOptions<AdminOptions> admin)
    {
        _admin = admin.Value;
    }

    [BindProperty]
    public string Username { get; set; } = string.Empty;

    [BindProperty]
    public string Password { get; set; } = string.Empty;

    public string? Error { get; set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (string.IsNullOrWhiteSpace(_admin.Password))
        {
            Error = "Admin password is not configured (Admin:Password).";
            return Page();
        }

        var expectedUser = string.IsNullOrWhiteSpace(_admin.Username) ? "admin" : _admin.Username;
        var userOk = string.Equals(Username?.Trim(), expectedUser, StringComparison.OrdinalIgnoreCase);
        var passOk = string.Equals(Password, _admin.Password, StringComparison.Ordinal);
        if (!userOk || !passOk)
        {
            Error = "Invalid username or password.";
            return Page();
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, expectedUser)],
            AdminAuthenticationDefaults.Scheme);
        await HttpContext.SignInAsync(
            AdminAuthenticationDefaults.Scheme,
            new ClaimsPrincipal(identity));
        return RedirectToPage("/Admin/Map");
    }

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync(AdminAuthenticationDefaults.Scheme);
        return RedirectToPage("/Admin/Login");
    }
}
