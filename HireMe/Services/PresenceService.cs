using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace HireMe.Services;

public interface IPresenceService
{
    void MarkUserOnline(string userId);
    void MarkUserOffline(string userId);
    bool IsUserOnline(string userId);
}

public class PresenceService : IPresenceService
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, int> _connectionCounts = new();
    private const string ONLINE_PREFIX = "presence:online:";
    private readonly TimeSpan _presenceTimeout = TimeSpan.FromMinutes(5);

    public PresenceService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public void MarkUserOnline(string userId)
    {
        if (string.IsNullOrEmpty(userId))
            return;

        // Increment connection count (user might have multiple connections)
        _connectionCounts.AddOrUpdate(userId, 1, (key, count) => count + 1);

        // Update cache with sliding expiration
        var cacheKey = ONLINE_PREFIX + userId;
        _cache.Set(cacheKey, true, new MemoryCacheEntryOptions
        {
            SlidingExpiration = _presenceTimeout
        });
    }

    public void MarkUserOffline(string userId)
    {
        if (string.IsNullOrEmpty(userId))
            return;

        // Decrement connection count
        _connectionCounts.AddOrUpdate(userId, 0, (key, count) => Math.Max(0, count - 1));

        // If no more connections, remove from cache
        if (_connectionCounts.TryGetValue(userId, out var count) && count == 0)
        {
            var cacheKey = ONLINE_PREFIX + userId;
            _cache.Remove(cacheKey);
            _connectionCounts.TryRemove(userId, out _);
        }
    }

    public bool IsUserOnline(string userId)
    {
        if (string.IsNullOrEmpty(userId))
            return false;

        var cacheKey = ONLINE_PREFIX + userId;
        return _cache.TryGetValue(cacheKey, out _);
    }
}
