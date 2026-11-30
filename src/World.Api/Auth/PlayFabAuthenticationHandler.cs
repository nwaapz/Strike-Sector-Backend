using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using StrikeSector.World.Domain.Auth;
using StrikeSector.World.Infrastructure.Auth;

namespace StrikeSector.World.Api.Auth;

public sealed class PlayFabAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IPlayFabTokenValidator _validator;
    private readonly PlayFabOptions _playFab;
    private readonly IHostEnvironment _environment;

    public PlayFabAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IPlayFabTokenValidator validator,
        IOptions<PlayFabOptions> playFab,
        IHostEnvironment environment)
        : base(options, logger, encoder)
    {
        _validator = validator;
        _playFab = playFab.Value;
        _environment = environment;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (_environment.IsDevelopment()
            && _playFab.AllowDevBypass
            && Request.Headers.TryGetValue(PlayFabAuthenticationDefaults.DevBypassHeader, out var devId)
            && !string.IsNullOrWhiteSpace(devId))
        {
            return Success(new PlayFabIdentity(devId.ToString().Trim(), ReadDisplayNameHeader()));
        }

        if (!TryGetSessionTicket(out var ticket) || string.IsNullOrWhiteSpace(ticket))
            return AuthenticateResult.NoResult();

        var identity = await _validator.ValidateAsync(ticket, Context.RequestAborted);
        if (identity is null)
            return AuthenticateResult.Fail("Invalid PlayFab session ticket.");

        if (string.IsNullOrWhiteSpace(identity.DisplayName))
        {
            var headerName = ReadDisplayNameHeader();
            if (!string.IsNullOrWhiteSpace(headerName))
                identity = identity with { DisplayName = headerName };
        }

        return Success(identity);
    }

    private bool TryGetSessionTicket(out string ticket)
    {
        ticket = string.Empty;
        var header = Request.Headers.Authorization.ToString();
        if (header.StartsWith(PlayFabAuthenticationDefaults.AuthorizationPrefix, StringComparison.OrdinalIgnoreCase))
        {
            ticket = header[PlayFabAuthenticationDefaults.AuthorizationPrefix.Length..].Trim();
            return ticket.Length > 0;
        }

        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            ticket = header["Bearer ".Length..].Trim();
            return ticket.Length > 0;
        }

        if (Request.Query.TryGetValue("access_token", out var queryTicket) && !string.IsNullOrWhiteSpace(queryTicket))
        {
            ticket = queryTicket.ToString();
            return true;
        }

        return false;
    }

    private string? ReadDisplayNameHeader()
    {
        if (!Request.Headers.TryGetValue(PlayFabAuthenticationDefaults.DevDisplayNameHeader, out var headerName)
            || string.IsNullOrWhiteSpace(headerName))
            return null;

        return headerName.ToString().Trim();
    }

    private AuthenticateResult Success(PlayFabIdentity identity)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, identity.PlayFabId),
            new(PlayFabClaimTypes.PlayFabId, identity.PlayFabId),
        };
        if (!string.IsNullOrWhiteSpace(identity.DisplayName))
        {
            claims.Add(new Claim(ClaimTypes.Name, identity.DisplayName));
            claims.Add(new Claim(PlayFabClaimTypes.DisplayName, identity.DisplayName));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
