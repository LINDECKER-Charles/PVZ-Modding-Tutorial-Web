using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace BoilerplateJWT.Infrastructure.Services.Security.RateLimiting
{
    public class RateLimiter : IRateLimiter
    {
        private readonly IMemoryCache _cache;

        // Per-key locks: the check-then-increment must be a single critical section
        // for a given key. This guards a single in-process instance only; for a
        // multi-instance deployment the counter must live in a distributed store
        // (e.g. Redis with INCR + EXPIRE or a Lua script) to stay atomic across nodes.
        private readonly ConcurrentDictionary<string, object> _locks = new();

        public RateLimiter(IMemoryCache cache)
        {
            _cache = cache;
        }

        public bool IsAllowed(string key, int limit, TimeSpan window)
        {
            var gate = _locks.GetOrAdd(key, _ => new object());

            lock (gate)
            {
                int count = _cache.GetOrCreate(key, entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = window;
                    return 0;
                });

                if (count >= limit)
                    return false;

                // Relative expiration preserves the original sliding-window semantics.
                _cache.Set(key, count + 1, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = window
                });
                return true;
            }
        }
    }
}
