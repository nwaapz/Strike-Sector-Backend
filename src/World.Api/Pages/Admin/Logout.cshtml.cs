using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StrikeSector.World.Api.Auth;

namespace StrikeSector.World.Api.Pages.Admin;

public sealed class LogoutModel : PageModel
{
    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync(AdminAuthenticationDefaults.Scheme);
        return RedirectToPage("/Admin/Login");
    }
}
