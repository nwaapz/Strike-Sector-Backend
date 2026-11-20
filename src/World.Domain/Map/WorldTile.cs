using StrikeSector.World.Domain.Team;

namespace StrikeSector.World.Domain.Map;

public sealed class WorldTile
{
    public Guid Id { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public ClanType OwnerTeam { get; set; } = ClanType.None;
    public WorldStation? Station { get; set; }
}
