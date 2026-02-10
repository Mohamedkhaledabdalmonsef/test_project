using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace HireMe.Services;

public interface IChatPresenceService
{
    void JoinChatRoom(string userId, int jobConnectionId);
    void LeaveChatRoom(string userId, int jobConnectionId);
    bool IsUserInChatRoom(string userId, int jobConnectionId);
    void RemoveUserFromAllChats(string userId);
}

public class ChatPresenceService : IChatPresenceService
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, int>> _userChatRooms = new();
    private const string CHAT_PRESENCE_PREFIX = "chatpresence:";
    private readonly TimeSpan _presenceTimeout = TimeSpan.FromMinutes(10);

    public ChatPresenceService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public void JoinChatRoom(string userId, int jobConnectionId)
    {
        if (string.IsNullOrEmpty(userId))
            return;

        // Get or create the user's chat room dictionary
        var chatRooms = _userChatRooms.GetOrAdd(userId, _ => new ConcurrentDictionary<int, int>());

        // Increment connection count for this chat room (user might have multiple tabs/devices)
        chatRooms.AddOrUpdate(jobConnectionId, 1, (key, count) => count + 1);

        // Update cache with sliding expiration
        var cacheKey = $"{CHAT_PRESENCE_PREFIX}{userId}:{jobConnectionId}";
        _cache.Set(cacheKey, true, new MemoryCacheEntryOptions
        {
            SlidingExpiration = _presenceTimeout
        });
    }

    public void LeaveChatRoom(string userId, int jobConnectionId)
    {
        if (string.IsNullOrEmpty(userId))
            return;

        // Get the user's chat room dictionary
        if (!_userChatRooms.TryGetValue(userId, out var chatRooms))
            return;

        // Decrement connection count
        chatRooms.AddOrUpdate(jobConnectionId, 0, (key, count) => Math.Max(0, count - 1));

        // If no more connections to this chat room, remove from cache
        if (chatRooms.TryGetValue(jobConnectionId, out var count) && count == 0)
        {
            var cacheKey = $"{CHAT_PRESENCE_PREFIX}{userId}:{jobConnectionId}";
            _cache.Remove(cacheKey);
            chatRooms.TryRemove(jobConnectionId, out _);

            // Clean up empty user entries
            if (chatRooms.IsEmpty)
            {
                _userChatRooms.TryRemove(userId, out _);
            }
        }
    }

    public bool IsUserInChatRoom(string userId, int jobConnectionId)
    {
        if (string.IsNullOrEmpty(userId))
            return false;

        var cacheKey = $"{CHAT_PRESENCE_PREFIX}{userId}:{jobConnectionId}";
        return _cache.TryGetValue(cacheKey, out _);
    }

    public void RemoveUserFromAllChats(string userId)
    {
        if (string.IsNullOrEmpty(userId))
            return;

        if (_userChatRooms.TryRemove(userId, out var chatRooms))
        {
            // Remove all cache entries for this user
            foreach (var jobConnectionId in chatRooms.Keys)
            {
                var cacheKey = $"{CHAT_PRESENCE_PREFIX}{userId}:{jobConnectionId}";
                _cache.Remove(cacheKey);
            }
        }
    }
}
