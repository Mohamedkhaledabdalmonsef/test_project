using Microsoft.Extensions.Caching.Memory;

namespace HireMe.Cache
{
    public class GoogleLoginData
    {
        public string Email { get; set; }
        public bool EmailVerified { get; set; }
        public string GivenName { get; set; }
        public string Surname { get; set; }
    }

    public interface ITemporarySessionStore
    {
        Task SetAsync(string sessionId, string userId, TimeSpan ttl);
        Task<string?> GetAsync(string sessionId);
        Task RemoveAsync(string sessionId);
        Task StoreGoogleLoginSession(string sessionId, GoogleLoginData data, TimeSpan ttl);
        Task<GoogleLoginData?> GetGoogleLoginSession(string sessionId);
    }
    public class MemoryTemporarySessionStore : ITemporarySessionStore
    {
        private readonly IMemoryCache _cache;

        public MemoryTemporarySessionStore(IMemoryCache cache)
        {
            _cache = cache;
        }

        public Task SetAsync(string sessionId, string userId, TimeSpan ttl)
        {
            var options = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ttl
            };
            _cache.Set(GetKey(sessionId), userId, options);
            return Task.CompletedTask;
        }

        public Task<string?> GetAsync(string sessionId)
        {
            _cache.TryGetValue(GetKey(sessionId), out string? userId);
            return Task.FromResult(userId);
        }

        public Task RemoveAsync(string sessionId)
        {
            _cache.Remove(GetKey(sessionId));
            return Task.CompletedTask;
        }

        public Task StoreGoogleLoginSession(string sessionId, GoogleLoginData data, TimeSpan ttl)
        {
            var options = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ttl
            };
            _cache.Set(GetGoogleLoginKey(sessionId), data, options);
            return Task.CompletedTask;
        }

        public Task<GoogleLoginData?> GetGoogleLoginSession(string sessionId)
        {
            _cache.TryGetValue(GetGoogleLoginKey(sessionId), out GoogleLoginData? data);
            return Task.FromResult(data);
        }

        private static string GetKey(string sessionId) => $"2fa:session:{sessionId}";
        private static string GetGoogleLoginKey(string sessionId) => $"google:session:{sessionId}";
    }
}
