namespace StrikeSector.World.Infrastructure.Cache;

public static class WorldCacheKeys
{
    public const string Bounds = "world:bounds";
    public const string Terrain = "world:terrain";
    public const string Fields = "world:fields";
    public const string Catalog = "world:catalog";

    public static string Wallet(string playFabId) => "wallet:" + playFabId;
}
