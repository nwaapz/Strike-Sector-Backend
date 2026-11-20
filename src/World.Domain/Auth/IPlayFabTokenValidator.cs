namespace StrikeSector.World.Domain.Auth;

public interface IPlayFabTokenValidator
{
    Task<PlayFabIdentity?> ValidateAsync(string sessionTicket, CancellationToken cancellationToken);
}
