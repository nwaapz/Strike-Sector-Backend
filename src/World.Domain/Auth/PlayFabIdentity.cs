namespace StrikeSector.World.Domain.Auth;

/// <summary>
/// Canonical player key is <see cref="PlayFabId"/> (PlayFab title player id). Display name is a label only.
/// </summary>
public sealed record PlayFabIdentity(string PlayFabId, string? DisplayName);
