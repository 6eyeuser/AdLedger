using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace AdLedger.Api.Reports;

public sealed class ReportCache(
    IConnectionMultiplexer? redis,
    IMemoryCache memory,
    ILogger<ReportCache> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromSeconds(60);

    public async Task<T> GetOrCreateAsync<T>(
        int tenantId,
        long dataVersion,
        string keySuffix,
        Func<Task<T>> factory)
    {
        var cacheKey = $"adledger:t:{tenantId}:v:{dataVersion}:{keySuffix}";

        // L1 is always present. Redis is optional in this deployment, so without
        // this every 7d/30d/90d toggle re-queried RDS from cold.
        if (memory.TryGetValue(cacheKey, out var local) && local is T cachedLocal)
        {
            return cachedLocal;
        }

        if (redis is { IsConnected: true })
        {
            try
            {
                var db = redis.GetDatabase();
                var cached = await db.StringGetAsync(cacheKey);
                if (cached.HasValue)
                {
                    var deserialized = JsonSerializer.Deserialize<T>(cached.ToString(), JsonOptions);
                    if (deserialized is not null)
                    {
                        memory.Set(cacheKey, deserialized, DefaultTtl);
                        return deserialized;
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "redis_read_failed key={CacheKey}", cacheKey);
            }
        }

        var value = await factory();

        if (value is not null)
        {
            memory.Set(cacheKey, value, DefaultTtl);
        }

        if (redis is { IsConnected: true })
        {
            try
            {
                var db = redis.GetDatabase();
                var payload = JsonSerializer.Serialize(value, JsonOptions);
                await db.StringSetAsync(cacheKey, payload, DefaultTtl);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "redis_write_failed key={CacheKey}", cacheKey);
            }
        }

        return value;
    }
}