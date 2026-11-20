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
