namespace StrikeSector.World.Domain.Map;

/// <summary>
/// Named geo land from Natural Earth. Keep in sync with admin-hex-map.js.
/// </summary>
public static class WorldTerrain
{
    public const float LonWest = -25f;
    public const float LonEast = 180f;
    public const float LatSouth = 8f;
    public const float LatNorth = 77f;

    private static readonly float[][] NoLines = [];
    private static readonly float[] NoPoints = [];

    private static readonly float[][] Rings =
        [
            [106.97f, 76.97f, 114.13f, 75.85f, 109.4f, 74.18f, 123.2f, 72.97f, 123.26f, 73.74f, 126.98f, 73.57f, 131.29f, 70.79f, 132.25f, 71.84f, 139.87f, 71.49f, 139.15f, 72.42f, 140.47f, 72.85f, 149.5f, 72.2f, 152.97f, 70.84f, 159.0f, 70.87f, 160.94f, 69.44f, 167.84f, 69.58f, 169.58f, 68.69f, 170.82f, 69.01f, 170.01f, 69.65f, 170.45f, 70.1f, 175.72f, 69.88f, 180.0f, 68.96f, 180.0f, 64.98f, 177.41f, 64.61f, 179.23f, 62.3f, 173.68f, 61.65f, 170.33f, 59.88f, 168.9f, 60.57f, 163.54f, 59.87f, 162.02f, 58.24f, 163.19f, 57.62f, 162.12f, 54.86f, 160.37f, 54.34f, 160.02f, 53.2f, 158.53f, 52.96f, 156.79f, 51.01f, 155.43f, 55.38f, 155.91f, 56.77f, 163.67f, 61.14f, 164.47f, 62.55f, 160.12f, 60.54f, 159.3f, 61.77f, 156.72f, 61.43f, 154.22f, 59.76f, 155.04f, 59.15f, 151.27f, 58.78f, 151.34f, 59.5f, 149.78f, 59.66f, 142.2f, 59.04f, 135.13f, 54.73f, 138.16f, 53.76f, 139.9f, 54.19f, 141.35f, 53.09f, 140.06f, 48.45f, 134.87f, 43.4f, 132.28f, 43.28f, 127.53f, 39.76f, 129.46f, 36.78f, 129.09f, 35.08f, 126.49f, 34.39f, 126.12f, 36.73f, 126.86f, 36.89f, 124.71f, 38.11f, 125.32f, 39.55f, 121.05f, 38.9f, 122.17f, 40.42f, 121.64f, 40.95f, 117.53f, 38.74f, 119.7f, 37.16f, 120.82f, 37.87f, 122.36f, 37.45f, 119.15f, 34.91f, 121.91f, 31.69f, 121.26f, 30.68f, 122.09f, 29.83f, 121.68f, 28.23f, 118.66f, 24.55f, 115.89f, 22.78f, 110.79f, 21.4f, 110.44f, 20.34f, 108.52f, 21.72f, 105.88f, 19.75f, 109.34f, 13.43f, 109.2f, 11.67f, 105.16f, 8.6f, 105.08f, 9.92f, 100.1f, 13.41f, 99.15f, 9.96f, 100.46f, 7.43f, 98.27f, 8.0f, 98.76f, 11.44f, 97.16f, 16.93f, 95.37f, 15.71f, 94.19f, 16.04f, 93.66f, 19.73f, 91.42f, 22.77f, 90.5f, 22.81f, 90.27f, 21.84f, 86.98f, 21.5f, 86.5f, 20.15f, 80.32f, 15.9f, 79.86f, 10.36f, 77.51f, 8.0f, 73.53f, 15.99f, 72.63f, 21.36f, 70.47f, 20.88f, 66.37f, 25.43f, 61.5f, 25.08f, 57.4f, 25.74f, 56.49f, 27.14f, 53.49f, 26.81f, 51.52f, 27.87f, 50.12f, 30.15f, 48.94f, 30.32f, 47.97f, 29.98f, 48.42f, 28.55f, 50.81f, 24.75f, 51.01f, 26.01f, 51.59f, 25.8f, 51.79f, 24.02f, 54.01f, 24.12f, 56.36f, 26.4f, 56.85f, 24.24f, 59.81f, 22.31f, 57.83f, 20.24f, 57.69f, 18.94f, 55.27f, 17.23f, 44.18f, 12.59f, 43.48f, 12.64f, 42.65f, 16.77f, 39.14f, 21.29f, 38.49f, 23.69f, 34.63f, 28.06f, 34.92f, 29.5f, 33.92f, 27.65f, 32.32f, 29.76f, 35.53f, 23.1f, 36.87f, 22.0f, 37.48f, 18.61f, 43.32f, 12.39f, 42.72f, 11.74f, 44.61f, 10.44f, 51.11f, 12.02f, 49.46f, 6.81f, -13.05f, 8.0f, -16.61f, 12.17f, -17.62f, 14.73f, -16.15f, 18.11f, -16.97f, 21.89f, -14.44f, 26.25f, -9.56f, 29.93f, -9.3f, 32.56f, -5.93f, 35.76f, -2.17f, 35.17f, 1.47f, 36.61f, 9.51f, 37.35f, 11.1f, 36.9f, 10.34f, 33.79f, 19.09f, 30.27f, 20.13f, 32.24f, 21.54f, 32.84f, 28.91f, 30.87f, 30.98f, 31.56f, 33.77f, 30.97f, 36.0f, 34.64f, 36.16f, 36.65f, 27.64f, 36.66f, 26.17f, 39.46f, 29.24f, 41.22f, 33.51f, 42.02f, 38.35f, 40.95f, 41.55f, 41.54f, 41.45f, 42.65f, 36.68f, 45.24f, 39.12f, 47.26f, 34.96f, 46.27f, 36.33f, 45.11f, 33.88f, 44.36f, 32.45f, 45.33f, 33.3f, 46.08f, 30.75f, 46.58f, 27.67f, 42.58f, 28.81f, 41.05f, 26.36f, 40.15f, 24.93f, 40.95f, 23.71f, 40.69f, 23.9f, 39.96f, 22.63f, 40.26f, 24.04f, 37.66f, 23.12f, 37.92f, 23.15f, 36.42f, 22.49f, 36.41f, 19.41f, 40.25f, 19.54f, 41.72f, 13.14f, 45.74f, 12.33f, 45.38f, 12.59f, 44.09f, 18.48f, 40.17f, 16.87f, 40.44f, 17.05f, 38.9f, 16.1f, 37.99f, 15.41f, 40.05f, 8.89f, 44.37f, 6.53f, 43.13f, 3.1f, 43.08f, 3.04f, 41.89f, 0.81f, 41.01f, 0.11f, 38.74f, -2.15f, 36.67f, -5.38f, 35.95f, -6.52f, 36.94f, -8.9f, 36.87f, -9.39f, 43.03f, -1.38f, 44.02f, -1.19f, 46.01f, -4.59f, 48.68f, -1.62f, 48.64f, -1.93f, 49.78f, 1.34f, 50.13f, 4.71f, 53.09f, 8.12f, 53.53f, 8.8f, 54.02f, 8.12f, 55.52f, 8.54f, 57.11f, 10.58f, 57.73f, 10.91f, 56.46f, 9.65f, 55.47f, 10.94f, 54.01f, 19.66f, 54.43f, 21.27f, 55.19f, 21.58f, 57.41f, 24.12f, 57.03f, 24.43f, 58.38f, 23.34f, 59.19f, 29.12f, 60.03f, 22.87f, 59.85f, 21.32f, 60.72f, 21.54f, 63.19f, 25.4f, 65.11f, 23.9f, 66.01f, 22.18f, 65.72f, 21.37f, 64.41f, 17.85f, 62.75f, 17.12f, 61.34f, 18.79f, 60.08f, 16.83f, 58.72f, 15.88f, 56.1f, 12.94f, 55.36f, 10.36f, 59.47f, 8.38f, 58.31f, 5.67f, 58.59f, 4.99f, 61.97f, 10.53f, 64.49f, 14.76f, 67.81f, 19.18f, 69.82f, 28.17f, 71.19f, 31.29f, 70.45f, 30.01f, 70.19f, 31.1f, 69.56f, 36.51f, 69.06f, 41.06f, 67.46f, 41.13f, 66.79f, 38.38f, 66.0f, 33.18f, 66.63f, 34.81f, 65.9f, 34.94f, 64.41f, 37.01f, 63.85f, 36.52f, 64.78f, 37.18f, 65.14f, 39.59f, 64.52f, 40.44f, 64.76f, 39.76f, 65.5f, 42.09f, 66.48f, 43.95f, 66.07f, 44.53f, 66.76f, 43.45f, 68.57f, 46.25f, 68.25f, 46.82f, 67.69f, 45.56f, 67.01f, 46.35f, 66.67f, 53.72f, 68.86f, 54.47f, 68.81f, 53.49f, 68.2f, 58.8f, 68.88f, 59.94f, 68.28f, 61.08f, 68.94f, 60.03f, 69.52f, 60.55f, 69.85f, 68.51f, 68.09f, 69.18f, 68.62f, 66.93f, 69.45f, 66.69f, 71.03f, 69.94f, 73.04f, 72.8f, 72.22f, 71.85f, 71.41f, 72.79f, 70.39f, 72.56f, 69.02f, 73.67f, 68.41f, 71.28f, 66.32f, 72.42f, 66.17f, 75.05f, 67.76f, 74.94f, 68.99f, 73.6f, 69.63f, 74.4f, 70.63f, 73.1f, 71.45f, 74.89f, 72.12f, 74.66f, 72.83f, 75.68f, 72.3f, 75.29f, 71.34f, 76.36f, 71.15f, 75.9f, 71.87f, 77.58f, 72.27f, 81.5f, 71.75f, 80.51f, 73.65f, 86.82f, 73.94f, 86.01f, 74.46f, 87.17f, 75.12f, 100.76f, 76.43f, 101.99f, 77.29f],
            [-3.01f, 58.63f, -4.07f, 57.55f, -1.96f, 57.68f, -3.12f, 55.97f, 1.68f, 52.74f, 1.45f, 51.29f, -5.25f, 49.96f, -5.78f, 50.16f, -3.41f, 51.43f, -5.27f, 51.99f, -4.22f, 52.3f, -4.58f, 53.5f, -2.95f, 53.98f, -4.84f, 54.79f, -5.05f, 55.78f, -5.59f, 55.31f, -6.15f, 56.79f, -5.01f, 58.63f],
            [140.98f, 37.14f, 140.25f, 35.14f, 137.22f, 34.61f, 135.79f, 33.46f, 135.08f, 34.6f, 130.99f, 33.89f, 132.0f, 33.15f, 131.33f, 31.45f, 130.2f, 31.42f, 130.45f, 32.32f, 129.41f, 33.3f, 132.62f, 35.43f, 135.68f, 35.53f, 136.72f, 37.3f, 137.39f, 36.83f, 139.43f, 38.22f, 139.88f, 40.56f, 141.37f, 41.38f, 141.88f, 39.18f],
            [57.54f, 70.72f, 53.68f, 70.76f, 51.46f, 72.01f, 55.63f, 75.08f, 61.17f, 76.25f, 68.85f, 76.54f, 58.48f, 74.31f, 55.42f, 72.37f],
            [-14.51f, 66.46f, -14.74f, 65.81f, -13.61f, 65.13f, -18.66f, 63.5f, -22.76f, 63.96f, -21.78f, 64.4f, -23.96f, 64.89f, -22.23f, 65.38f, -24.33f, 65.61f, -22.13f, 66.41f, -20.58f, 65.73f],
            [121.32f, 18.5f, 122.25f, 18.48f, 122.52f, 17.09f, 121.73f, 14.33f, 123.95f, 13.78f, 124.08f, 12.54f, 120.63f, 13.86f, 120.99f, 14.53f, 120.07f, 14.97f, 119.88f, 16.36f],
            [143.91f, 44.17f, 145.32f, 44.38f, 145.54f, 43.26f, 143.18f, 42.0f, 141.61f, 42.68f, 141.07f, 41.58f, 139.96f, 41.57f, 139.82f, 42.56f, 141.38f, 43.39f, 141.97f, 45.55f],
            [143.65f, 50.75f, 144.65f, 48.98f, 143.17f, 49.31f, 142.56f, 47.86f, 143.51f, 46.14f, 142.75f, 46.74f, 142.09f, 45.97f, 141.59f, 51.94f, 142.21f, 54.23f],
            [-22.35f, 70.13f, -18.47f, 76.99f, -21.68f, 76.63f, -19.83f, 76.1f, -19.6f, 75.25f, -20.67f, 75.16f, -19.37f, 74.3f, -23.57f, 73.31f, -22.3f, 72.18f, -24.79f, 72.33f, -21.75f, 70.66f, -25.0f, 70.2f],
            [-6.79f, 52.26f, -9.98f, 51.82f, -9.17f, 52.86f, -9.69f, 53.88f, -6.73f, 55.17f, -5.66f, 54.55f],
            [145.09f, 75.56f, 144.3f, 74.82f, 138.96f, 74.61f, 136.97f, 75.26f, 138.83f, 76.14f],
            [15.52f, 38.23f, 15.1f, 36.62f, 12.43f, 37.61f],
            [9.21f, 41.21f, 9.67f, 39.18f, 8.81f, 38.91f, 8.16f, 40.95f],
            [110.34f, 18.68f, 108.66f, 18.51f, 108.63f, 19.37f, 110.79f, 20.08f],
            [121.18f, 22.79f, 120.75f, 21.97f, 120.11f, 23.56f, 121.5f, 25.3f],
        ];

    private static readonly float[][] Lakes =
        [
            [52.85f, 41.2f, 52.8f, 40.05f, 53.49f, 39.91f, 53.6f, 39.55f, 53.12f, 39.35f, 53.87f, 38.95f, 54.02f, 36.85f, 51.76f, 36.61f, 49.08f, 37.67f, 48.96f, 39.08f, 49.55f, 40.19f, 50.37f, 40.28f, 47.46f, 43.04f, 47.65f, 43.88f, 47.46f, 43.56f, 46.71f, 44.5f, 47.46f, 45.68f, 51.18f, 47.11f, 53.07f, 46.86f, 52.77f, 45.57f, 53.2f, 45.33f, 51.42f, 45.36f, 51.02f, 44.85f, 51.54f, 44.53f, 50.25f, 44.46f, 51.3f, 43.17f, 52.6f, 42.76f, 52.83f, 41.23f],
            [106.58f, 52.8f, 106.54f, 52.94f, 108.04f, 53.86f, 109.05f, 55.03f, 109.19f, 55.54f, 109.93f, 55.71f, 109.22f, 53.62f, 109.0f, 53.78f, 108.6f, 53.44f, 108.8f, 53.38f, 108.76f, 53.2f, 108.46f, 53.14f, 108.18f, 52.8f, 106.64f, 52.32f, 105.24f, 51.52f, 104.3f, 51.5f, 103.62f, 51.74f, 105.06f, 52.0f, 106.26f, 52.62f],
            [29.84f, 61.23f, 30.85f, 61.78f, 32.53f, 61.12f, 32.94f, 60.64f, 32.6f, 60.53f, 32.58f, 60.21f, 31.7f, 60.24f, 31.51f, 59.92f, 31.11f, 59.93f, 31.11f, 60.15f, 30.5f, 60.84f],
            [78.99f, 46.75f, 79.25f, 46.65f, 78.45f, 46.3f, 75.61f, 46.51f, 75.46f, 46.67f, 75.41f, 46.47f, 74.91f, 46.4f, 74.77f, 46.11f, 74.28f, 46.0f, 74.1f, 44.99f, 73.44f, 45.61f, 73.44f, 45.81f, 73.74f, 46.01f, 73.68f, 46.18f, 74.02f, 46.2f, 74.09f, 46.43f, 74.94f, 46.82f, 77.86f, 46.65f, 78.3f, 46.47f, 78.4f, 46.66f],
            [13.98f, 59.2f, 13.92f, 58.9f, 12.46f, 58.51f, 12.52f, 58.88f, 13.59f, 59.34f],
            [35.71f, 62.28f, 36.39f, 61.28f, 36.11f, 61.02f, 35.35f, 60.95f, 34.87f, 61.12f, 35.58f, 61.09f, 34.86f, 61.55f, 34.27f, 62.22f, 34.67f, 62.23f, 34.63f, 62.45f, 35.08f, 62.14f, 35.46f, 62.26f, 34.61f, 62.76f, 35.23f, 62.68f],
            [58.31f, 45.06f, 58.71f, 45.83f, 59.3f, 46.0f, 58.67f, 45.46f, 58.62f, 44.82f, 58.36f, 44.42f, 58.22f, 44.85f],
            [60.78f, 46.09f, 60.72f, 46.37f, 60.13f, 46.36f, 60.0f, 46.57f, 60.75f, 46.64f, 60.58f, 46.78f, 61.13f, 46.45f, 61.53f, 46.68f, 61.22f, 46.24f, 60.86f, 46.09f],
        ];

    public static bool IsLand(
        int x,
        int y,
        WorldBounds bounds,
        IReadOnlyDictionary<(int X, int Y), TerrainPaintKind>? paint = null)
    {
        if (paint is not null && paint.TryGetValue((x, y), out var kind))
            return kind == TerrainPaintKind.Land;

        ToLonLat(x, y, bounds, out var lon, out var lat);
        var geo = Resolve(bounds.GeoId);
        if (geo.FilterAfrica && IsAfrica(lon, lat))
            return false;
        var inland = InAny(lon, lat, geo.Rings);
        if (!inland)
            return false;
        if (!bounds.InlandWater)
            return true;
        if (NearPoints(lon, lat, geo.Bridges, geo.BridgeRadius))
            return true;
        if (InAny(lon, lat, geo.Lakes) || NearLines(lon, lat, geo.Rivers, geo.RiverWidth))
            return false;
        return true;
    }

    public static bool IsLand(int x, int y) => IsLand(x, y, WorldBounds.Default());

    public static bool IsInGeo(int x, int y, WorldBounds bounds)
    {
        ToLonLat(x, y, bounds, out var lon, out var lat);
        var geo = Resolve(bounds.GeoId);
        if (geo.FilterAfrica && IsAfrica(lon, lat))
            return false;
        return InAny(lon, lat, geo.Rings);
    }

    public static TerrainPaintKind ResolveKind(
        int x,
        int y,
        WorldBounds bounds,
        IReadOnlyDictionary<(int X, int Y), TerrainPaintKind>? paint = null)
    {
        if (paint is not null && paint.TryGetValue((x, y), out var kind))
            return kind;
        if (IsLand(x, y, bounds))
            return TerrainPaintKind.Land;
        if (IsInGeo(x, y, bounds))
            return TerrainPaintKind.Water;
        return bounds.OutsideBlack ? TerrainPaintKind.Void : TerrainPaintKind.Water;
    }

    public static int CountLandCells(
        WorldBounds bounds,
        IReadOnlyDictionary<(int X, int Y), TerrainPaintKind>? paint = null)
    {
        var count = 0;
        for (var cx = bounds.MinX; cx <= bounds.MaxX; cx++)
        {
            for (var cy = bounds.MinY; cy <= bounds.MaxY; cy++)
            {
                if (IsLand(cx, cy, bounds, paint))
                    count++;
            }
        }
        return count;
    }

    public static int CountMainlandCells(
        WorldBounds bounds,
        IReadOnlyDictionary<(int X, int Y), TerrainPaintKind>? paint = null)
    {
        var width = bounds.MaxX - bounds.MinX + 1;
        var height = bounds.MaxY - bounds.MinY + 1;
        if (width <= 0 || height <= 0)
            return 0;

        var land = new bool[width * height];
        for (var x = bounds.MinX; x <= bounds.MaxX; x++)
        {
            for (var y = bounds.MinY; y <= bounds.MaxY; y++)
            {
                if (IsLand(x, y, bounds, paint))
                    land[Index(x, y, bounds.MinX, bounds.MinY, width)] = true;
            }
        }

        var visited = new bool[land.Length];
        var queue = new Queue<(int X, int Y)>();
        var mainland = 0;
        for (var x = bounds.MinX; x <= bounds.MaxX; x++)
        {
            for (var y = bounds.MinY; y <= bounds.MaxY; y++)
            {
                var i = Index(x, y, bounds.MinX, bounds.MinY, width);
                if (!land[i] || visited[i])
                    continue;

                var size = 0;
                visited[i] = true;
                queue.Enqueue((x, y));
                while (queue.Count > 0)
                {
                    var (cx, cy) = queue.Dequeue();
                    size++;
                    foreach (var (dx, dy) in EvenQNeighbors(cx, cy))
                    {
                        var nx = cx + dx;
                        var ny = cy + dy;
                        if (nx < bounds.MinX || nx > bounds.MaxX || ny < bounds.MinY || ny > bounds.MaxY)
                            continue;
                        var ni = Index(nx, ny, bounds.MinX, bounds.MinY, width);
                        if (!land[ni] || visited[ni])
                            continue;
                        visited[ni] = true;
                        queue.Enqueue((nx, ny));
                    }
                }

                if (size > mainland)
                    mainland = size;
            }
        }

        return mainland;
    }

    private static int Index(int x, int y, int minX, int minY, int width) =>
        (x - minX) + (y - minY) * width;

    private static ReadOnlySpan<(int Dx, int Dy)> EvenQNeighbors(int x, int y) =>
        (x & 1) == 0
            ? EvenQEvenCol
            : EvenQOddCol;

    private static readonly (int Dx, int Dy)[] EvenQEvenCol =
        [(1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (0, 1)];

    private static readonly (int Dx, int Dy)[] EvenQOddCol =
        [(1, 1), (1, 0), (0, -1), (-1, 0), (-1, 1), (0, 1)];

    public static int HexDistance(int x1, int y1, int x2, int y2)
    {
        // Convert the map's even-q offset coordinates to cube coordinates.
        var z1 = y1 - (x1 - (x1 & 1)) / 2;
        var z2 = y2 - (x2 - (x2 & 1)) / 2;
        var cubeY1 = -x1 - z1;
        var cubeY2 = -x2 - z2;
        return Math.Max(Math.Abs(x1 - x2), Math.Max(Math.Abs(cubeY1 - cubeY2), Math.Abs(z1 - z2)));
    }

    public static void ToLonLat(int x, int y, WorldBounds bounds, out float lon, out float lat)
    {
        var dx = Math.Max(1, bounds.MaxX - bounds.MinX);
        var dy = Math.Max(1, bounds.MaxY - bounds.MinY);
        var stretchX = Math.Clamp(bounds.StretchX, WorldBounds.MinStretch, WorldBounds.MaxStretch);
        var stretchY = Math.Clamp(bounds.StretchY, WorldBounds.MinStretch, WorldBounds.MaxStretch);
        var tx = (x - bounds.MinX) / (float)dx - 0.5f;
        var ty = (y - bounds.MinY) / (float)dy - 0.5f;
        var geo = Resolve(bounds.GeoId);
        var lonMid = (geo.LonWest + geo.LonEast) * 0.5f;
        var latMid = (geo.LatSouth + geo.LatNorth) * 0.5f;
        lon = lonMid + tx * (geo.LonEast - geo.LonWest) / stretchX;
        lat = latMid + ty * (geo.LatSouth - geo.LatNorth) / stretchY;
    }

    private static GeoWindow Resolve(string? geoId)
    {
        if (WorldGeo.Normalize(geoId) == WorldGeo.Ukraine)
        {
            return new GeoWindow(
                WorldGeoUkraine.LonWest,
                WorldGeoUkraine.LonEast,
                WorldGeoUkraine.LatSouth,
                WorldGeoUkraine.LatNorth,
                FilterAfrica: false,
                WorldGeoUkraine.Rings,
                WorldGeoUkraine.Lakes,
                WorldGeoUkraine.Rivers,
                WorldGeoUkraine.Bridges,
                WorldGeoUkraine.RiverWidth,
                WorldGeoUkraine.BridgeRadius);
        }

        return new GeoWindow(
            LonWest,
            LonEast,
            LatSouth,
            LatNorth,
            FilterAfrica: true,
            Rings,
            Lakes,
            NoLines,
            NoPoints,
            0f,
            0f);
    }

    private static bool IsAfrica(float lon, float lat) => lon < 35f && lat < 32f;

    private static bool InAny(float lon, float lat, float[][] rings)
    {
        foreach (var ring in rings)
        {
            if (PointInRing(lon, lat, ring))
                return true;
        }
        return false;
    }

    private static bool NearLines(float lon, float lat, float[][] lines, float width)
    {
        if (width <= 0f || lines.Length == 0)
            return false;
        var cos = MathF.Cos(lat * (MathF.PI / 180f));
        foreach (var line in lines)
        {
            for (var i = 0; i + 3 < line.Length; i += 2)
            {
                if (DistToSegment(lon, lat, line[i], line[i + 1], line[i + 2], line[i + 3], cos) <= width)
                    return true;
            }
        }
        return false;
    }

    private static bool NearPoints(float lon, float lat, float[] points, float radius)
    {
        if (radius <= 0f || points.Length < 2)
            return false;
        var cos = MathF.Cos(lat * (MathF.PI / 180f));
        for (var i = 0; i + 1 < points.Length; i += 2)
        {
            var dx = (lon - points[i]) * cos;
            var dy = lat - points[i + 1];
            if (dx * dx + dy * dy <= radius * radius)
                return true;
        }
        return false;
    }

    private static float DistToSegment(
        float lon,
        float lat,
        float ax,
        float ay,
        float bx,
        float by,
        float cos)
    {
        var dx = (bx - ax) * cos;
        var dy = by - ay;
        var px = (lon - ax) * cos;
        var py = lat - ay;
        if (dx == 0f && dy == 0f)
            return MathF.Sqrt(px * px + py * py);
        var t = Math.Clamp((px * dx + py * dy) / (dx * dx + dy * dy), 0f, 1f);
        var ex = px - t * dx;
        var ey = py - t * dy;
        return MathF.Sqrt(ex * ex + ey * ey);
    }

    private readonly record struct GeoWindow(
        float LonWest,
        float LonEast,
        float LatSouth,
        float LatNorth,
        bool FilterAfrica,
        float[][] Rings,
        float[][] Lakes,
        float[][] Rivers,
        float[] Bridges,
        float RiverWidth,
        float BridgeRadius);

    private static bool PointInRing(float lon, float lat, float[] ring)
    {
        var inside = false;
        var n = ring.Length / 2;
        var j = n - 1;
        for (var i = 0; i < n; i++)
        {
            var xi = ring[i * 2];
            var yi = ring[i * 2 + 1];
            var xj = ring[j * 2];
            var yj = ring[j * 2 + 1];
            var denom = yj - yi;
            var intersect = denom != 0f &&
                            ((yi > lat) != (yj > lat)) &&
                            (lon < (xj - xi) * (lat - yi) / denom + xi);
            if (intersect)
                inside = !inside;
            j = i;
        }
        return inside;
    }
}
