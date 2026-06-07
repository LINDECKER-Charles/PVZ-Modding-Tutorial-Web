using Microsoft.Extensions.Caching.Memory;

namespace BoilerplateJWT.Infrastructure.Services.Security.RateLimiting
{
    public class RateLimiter : IRateLimiter
    {
        private readonly IMemoryCache _cache;

        public RateLimiter(IMemoryCache cache)
        {
            _cache = cache;
        }

        public bool IsAllowed(string key, int limit, TimeSpan window)
        {
            int count = _cache.GetOrCreate(key, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = window;
                return 0;
            });

            if (count >= limit)
                return false;

            _cache.Set(key, count + 1, DateTimeOffset.Now.Add(window));
            return true;
        }
    }
}
