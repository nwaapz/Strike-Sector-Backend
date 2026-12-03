namespace StrikeSector.World.Domain.Team;

public sealed class UnitClan
{
    public const int MaxNameLength = 64;
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public List<ClanUnit> Units { get; set; } = [];
}
