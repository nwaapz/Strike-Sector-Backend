namespace StrikeSector.World.Domain.Contracts;

public sealed class WorldSnapshotDto
{
    public WorldSnapshotBoundsDto Bounds { get; init; } = new();
    public WorldPlayerPositionDto? Self { get; init; }
    public IReadOnlyList<WorldSnapshotPlayerDto> Players { get; init; } = [];
    public IReadOnlyList<WorldPlayerResourceDto> Resources { get; init; } = [];
    public IReadOnlyList<WorldSettlementDto> Settlements { get; init; } = [];
    public int BotHeadquarterInitialUnitCount { get; init; } = 10;
    public string LandBits { get; init; } = string.Empty;
    public string VoidBits { get; init; } = string.Empty;
}

public sealed class WorldResourcesDto
{
    public IReadOnlyList<WorldPlayerResourceDto> Resources { get; init; } = [];
}

public sealed record WorldSettlementDto(Guid Id, string Name, int X, int Y, string? OwnerPlayFabId,
    int DefenderCount);

public sealed class WorldSnapshotBoundsDto
{
    public int MinX { get; init; }
    public int MinY { get; init; }
    public int MaxX { get; init; }
    public int MaxY { get; init; }
    public float StretchX { get; init; } = 1f;
    public float StretchY { get; init; } = 1f;
    public string GeoId { get; init; } = string.Empty;
    public bool InlandWater { get; init; } = true;
    public bool OutsideBlack { get; init; }
}

public sealed class WorldSnapshotPlayerDto
{
    public string PlayFabId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public int X { get; init; }
    public int Y { get; init; }
}
