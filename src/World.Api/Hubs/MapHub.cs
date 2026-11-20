using Microsoft.AspNetCore.SignalR;

namespace StrikeSector.World.Api.Hubs;

public sealed class MapHub : Hub
{
    public Task SubscribeViewport(int minX, int minY, int maxX, int maxY)
    {
        return Groups.AddToGroupAsync(Context.ConnectionId, ViewportGroup(minX, minY, maxX, maxY));
    }

    public static string ViewportGroup(int minX, int minY, int maxX, int maxY) =>
        $"viewport:{minX}:{minY}:{maxX}:{maxY}";
}
