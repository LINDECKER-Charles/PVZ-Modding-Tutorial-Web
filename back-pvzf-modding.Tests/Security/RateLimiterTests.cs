using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    public class RateLimiterTests
    {
        private static RateLimiter NewLimiter() =>
            new(new MemoryCache(new MemoryCacheOptions()));

        [Fact]
        public void IsAllowed_UnderLimit_AllowsExactlyLimitRequests()
        {
            RateLimiter limiter = NewLimiter();
            TimeSpan window = TimeSpan.FromMinutes(1);

            for (int i = 0; i < 3; i++)
                Assert.True(limiter.IsAllowed("key", 3, window));

            // 4e requête refusée
            Assert.False(limiter.IsAllowed("key", 3, window));
        }

        [Fact]
        public void IsAllowed_DistinctKeys_AreCountedIndependently()
        {
            RateLimiter limiter = NewLimiter();
            TimeSpan window = TimeSpan.FromMinutes(1);

            Assert.True(limiter.IsAllowed("a", 1, window));
            Assert.False(limiter.IsAllowed("a", 1, window));

            // clé distincte : compteur séparé
            Assert.True(limiter.IsAllowed("b", 1, window));
        }

        [Fact]
        public void IsAllowed_LimitOfOne_SecondCallRefused()
        {
            RateLimiter limiter = NewLimiter();
            Assert.True(limiter.IsAllowed("k", 1, TimeSpan.FromSeconds(30)));
            Assert.False(limiter.IsAllowed("k", 1, TimeSpan.FromSeconds(30)));
        }

        [Fact]
        public void IsAllowed_AfterWindowExpiry_ResetsCounter()
        {
            RateLimiter limiter = NewLimiter();
            TimeSpan window = TimeSpan.FromMilliseconds(40);

            Assert.True(limiter.IsAllowed("exp", 1, window));
            Assert.False(limiter.IsAllowed("exp", 1, window));

            // attendre l'expiration de l'entrée de cache
            SpinWait.SpinUntil(() => false, 120);

            Assert.True(limiter.IsAllowed("exp", 1, window));
        }

        [Fact]
        public void IsAllowed_ConcurrentSameKey_NeverExceedsLimit()
        {
            RateLimiter limiter = NewLimiter();
            const int limit = 50;
            int allowed = 0;

            Parallel.For(0, 500, _ =>
            {
                if (limiter.IsAllowed("race", limit, TimeSpan.FromMinutes(5)))
                    Interlocked.Increment(ref allowed);
            });

            Assert.Equal(limit, allowed);
        }
    }
}
