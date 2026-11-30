using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrikeSector.World.Domain.Auth;

namespace StrikeSector.World.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/me")]
public sealed class MeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        var playFabId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var displayName = User.FindFirstValue(PlayFabClaimTypes.DisplayName)
            ?? User.FindFirstValue(ClaimTypes.Name);

        return Ok(new { playFabId, displayName });
    }
}
