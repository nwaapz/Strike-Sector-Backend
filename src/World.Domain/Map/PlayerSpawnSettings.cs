namespace StrikeSector.World.Domain.Map;

public sealed class PlayerSpawnSettings
{
    public int Id { get; set; } = 1;
    public Guid StartingCityId { get; set; }
}
