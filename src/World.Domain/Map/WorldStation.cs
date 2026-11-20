using StrikeSector.World.Domain.Team;

namespace StrikeSector.World.Domain.Map;

public sealed class WorldStation
{
    public Guid Id { get; set; }
    public Guid TileId { get; set; }
    public WorldTile Tile { get; set; } = null!;
    public StationType Type { get; set; }
    public ClanType OwnerTeam { get; set; } = ClanType.None;
    public string? PlayerId { get; set; }
}
