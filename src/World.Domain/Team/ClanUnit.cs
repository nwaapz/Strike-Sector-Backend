namespace StrikeSector.World.Domain.Team;

public sealed class ClanUnit
{
    public const int MaxIdLength = 64;
    public const int MaxDisplayNameLength = 80;
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public Guid ClanId { get; set; }
    public int GenerationSeconds { get; set; }
    public decimal InitialSecondsPerHex { get; set; }
    public bool IsAir { get; set; }
    public bool IsGround { get; set; }
    public bool IsWater { get; set; }
    public List<ClanUnitCost> Costs { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}
