namespace StrikeSector.World.Domain.Team;

/// <summary>
/// Who owns a tile or station this session. Independent of faction (army art).
/// Matches Unity <c>ClanType</c>.
/// </summary>
public enum ClanType
{
    None = 0,
    Blue = 1,
    Red = 2,
    Yellow = 3,
    Green = 4,
}
