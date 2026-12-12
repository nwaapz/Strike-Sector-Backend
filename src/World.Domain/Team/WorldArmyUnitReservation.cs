namespace StrikeSector.World.Domain.Team;

public sealed class WorldArmyUnitReservation
{
    public string Token { get; set; } = string.Empty;
    public string PlayFabId { get; set; } = string.Empty;
    public string UnitId { get; set; } = string.Empty;
    public long Amount { get; set; }
}
