using StrikeSector.World.Domain.Auth;

namespace StrikeSector.World.Infrastructure.Auth;

/// <summary>
/// Placeholder until PlayFab session tickets are verified against the title secret.
/// </summary>
public sealed class StubPlayFabTokenValidator : IPlayFabTokenValidator
{
    public Task<PlayFabIdentity?> ValidateAsync(string sessionTicket, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sessionTicket))
            return Task.FromResult<PlayFabIdentity?>(null);

        return Task.FromResult<PlayFabIdentity?>(new PlayFabIdentity(sessionTicket.Trim()));
    }
}
