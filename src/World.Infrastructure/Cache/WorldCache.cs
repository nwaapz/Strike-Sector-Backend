using System.Text.Json;
using StackExchange.Redis;

namespace StrikeSector.World.Infrastructure.Cache;

public sealed class WorldCache
{
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(10);

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = null
    };

    private readonly IDatabase _db;

    public WorldCache(IConnectionMultiplexer redis)
    {
        _db = redis.GetDatabase();
    }

    public async Task<T?> GetJsonAsync<T>(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _db.StringGetAsync(key);
        if (value.IsNullOrEmpty)
            return default;
        return JsonSerializer.Deserialize<T>((string)value!, Json);
    }

    public async Task SetJsonAsync<T>(string key, T value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var json = JsonSerializer.Serialize(value, Json);
        await _db.StringSetAsync(key, json, DefaultTtl);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _db.KeyDeleteAsync(key);
    }

    public async Task RemoveManyAsync(IEnumerable<string> keys, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var redisKeys = keys.Select(k => (RedisKey)k).ToArray();
        if (redisKeys.Length == 0)
            return;
        await _db.KeyDeleteAsync(redisKeys);
    }

    public async Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var multiplexer = _db.Multiplexer;
        foreach (var endpoint in multiplexer.GetEndPoints())
        {
            var server = multiplexer.GetServer(endpoint);
            var batch = new List<RedisKey>();
            await foreach (var key in server.KeysAsync(pattern: prefix + "*"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                batch.Add(key);
                if (batch.Count >= 256)
                {
                    await _db.KeyDeleteAsync(batch.ToArray());
                    batch.Clear();
                }
            }

            if (batch.Count > 0)
                await _db.KeyDeleteAsync(batch.ToArray());
        }
    }
}
