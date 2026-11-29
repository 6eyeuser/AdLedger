using System.Text.Json;
using StackExchange.Redis;

namespace AdLedger.Api.Reports;

public sealed class ReportCache(IConnectionMultiplexer? redis, ILogger<ReportCache> logger)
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