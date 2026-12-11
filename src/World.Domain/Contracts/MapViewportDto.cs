using StrikeSector.World.Domain.Map;
using StrikeSector.World.Domain.Team;

namespace StrikeSector.World.Domain.Contracts;

public sealed record MapViewportRequest(int MinX, int MinY, int MaxX, int MaxY);

public sealed record TileDto(
    Guid Id,
    int X,
    int Y,
    ClanType OwnerTeam,
    StationDto? Station);

public sealed record StationDto(
    Guid Id,
    StationType Type,
    ClanType OwnerTeam,
    string? PlayerId);

public sealed record MapViewportDto(IReadOnlyList<TileDto> Tiles);

public sealed record WorldBoundsDto(int MinX, int MinY, int MaxX, int MaxY);

public sealed record WorldPlayerResourceDto(string Name, long Amount, int ProductionPerTick = 0);

public sealed record WorldPlayerPositionDto(
    string PlayFabId,
    int X,
    int Y,
    bool IsNew,
    IReadOnlyList<WorldPlayerResourceDto> Resources);

public sealed record WorldStartingCityDto(
    Guid Id,
    string Name,
    int X,
    int Y);
