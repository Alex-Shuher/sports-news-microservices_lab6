using StackExchange.Redis;
using System.Text.Json;

namespace AuthService.Services;

public interface IRedisService
{
    Task SaveRefreshTokenAsync(string token, string userId, TimeSpan ttl);
    Task<string?> GetRefreshTokenUserIdAsync(string token);
    Task RemoveRefreshTokenAsync(string token);
    Task AddToBlacklistAsync(string token, TimeSpan ttl);
    Task<bool> IsBlacklistedAsync(string token);
}

public class RedisService : IRedisService
{
    private readonly IDatabase _redis;

    public RedisService(IConnectionMultiplexer redis)
    {
        _redis = redis.GetDatabase();
    }

    public async Task SaveRefreshTokenAsync(string token, string userId, TimeSpan ttl)
    {
        await _redis.StringSetAsync($"refresh:{token}", userId, ttl);
    }

    public async Task<string?> GetRefreshTokenUserIdAsync(string token)
    {
        return await _redis.StringGetAsync($"refresh:{token}");
    }

    public async Task RemoveRefreshTokenAsync(string token)
    {
        await _redis.KeyDeleteAsync($"refresh:{token}");
    }

    public async Task AddToBlacklistAsync(string token, TimeSpan ttl)
    {
        await _redis.StringSetAsync($"blacklist:{token}", "1", ttl);
    }

    public async Task<bool> IsBlacklistedAsync(string token)
    {
        return await _redis.KeyExistsAsync($"blacklist:{token}");
    }
}