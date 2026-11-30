using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using StrikeSector.World.Domain.Auth;
using StrikeSector.World.Infrastructure.Map;

namespace StrikeSector.World.Api.Hubs;

[Authorize]
public sealed class MapHub : Hub
{
    private readonly WorldSnapshotService _snapshot;

    public MapHub(WorldSnapshotService snapshot)
    {
        _snapshot = snapshot;
    }

    public override async Task OnConnectedAsync()
    {
        var playFabId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(playFabId))
            throw new HubException("Not authenticated.");

        var displayName = Context.User?.FindFirstValue(PlayFabClaimTypes.DisplayName)
            ?? Context.User?.FindFirstValue(ClaimTypes.Name);

        try
        {
            var snapshot = await _snapshot.BuildAsync(playFabId, displayName, Context.ConnectionAborted);
            await Clients.Caller.SendAsync("WorldSnapshot", snapshot, Context.ConnectionAborted);
        }
        catch (InvalidOperationException ex)
        {
            throw new HubException(ex.Message);
        }

        await base.OnConnectedAsync();
    }

    public Task SubscribeViewport(int minX, int minY, int maxX, int maxY)
    {
        return Groups.AddToGroupAsync(Context.ConnectionId, ViewportGroup(minX, minY, maxX, maxY));
    }

    public static string ViewportGroup(int minX, int minY, int maxX, int maxY) =>
        $"viewport:{minX}:{minY}:{maxX}:{maxY}";
}
