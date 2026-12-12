using System.Net;
using System.Security.Claims;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    /// <summary>
    /// Couvre <see cref="RateLimitFilter"/> : passage au handler suivant sous le plafond,
    /// 429 au-delà, composition de la clé de bucket (uid: si authentifié, ip: sinon),
    /// et assouplissement du plafond (x10) en environnement Development.
    /// </summary>
    public sealed class RateLimitFilterTests
    {
        private static ActionExecutingContext MakeContext(int? userId = null, string ip = "10.0.0.1", string path = "/api/x")
        {
            DefaultHttpContext http = new();
            http.Connection.RemoteIpAddress = IPAddress.Parse(ip);
            http.Request.Path = path;
            if (userId.HasValue)
                http.User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()) }, "test"));

            ActionContext actionContext = new(http, new RouteData(), new ActionDescriptor());
            return new ActionExecutingContext(
                actionContext,
                new List<IFilterMetadata>(),
                new Dictionary<string, object?>(),
                controller: null!);
        }

        private static RateLimitFilter MakeFilter(
            IRateLimiter limiter,
            int max,
            TimeSpan window,
            string environmentName = "Production")
        {
            return new RateLimitFilter(limiter, new FakeHostEnvironment(environmentName), max, window);
        }

        private static async Task<bool> Invoke(RateLimitFilter filter, ActionExecutingContext ctx)
        {
            bool nextCalled = false;
            await filter.OnActionExecutionAsync(ctx, () =>
            {
                nextCalled = true;
                return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), controller: null!));
            });
            return nextCalled;
        }

        [Fact]
        public async Task Allowed_CallsNext_NoResult()
        {
            RateLimitFilter filter = MakeFilter(new CapturingLimiter(allow: true), 5, TimeSpan.FromMinutes(1));
            ActionExecutingContext ctx = MakeContext();

            bool next = await Invoke(filter, ctx);

            Assert.True(next);
            Assert.Null(ctx.Result);
        }

        [Fact]
        public async Task Rejected_Sets429_DoesNotCallNext()
        {
            RateLimitFilter filter = MakeFilter(new CapturingLimiter(allow: false), 5, TimeSpan.FromMinutes(1));
            ActionExecutingContext ctx = MakeContext();

            bool next = await Invoke(filter, ctx);

            Assert.False(next);
            StatusCodeResult result = Assert.IsType<StatusCodeResult>(ctx.Result);
            Assert.Equal(429, result.StatusCode);
        }

        [Fact]
        public async Task Authenticated_KeyUsesUserId()
        {
            CapturingLimiter limiter = new(allow: true);
            RateLimitFilter filter = MakeFilter(limiter, 5, TimeSpan.FromMinutes(1));

            await Invoke(filter, MakeContext(userId: 42, path: "/api/auth/login"));

            Assert.Equal("rl:uid:42:/api/auth/login", limiter.LastKey);
        }

        [Fact]
        public async Task Anonymous_KeyUsesIp()
        {
            CapturingLimiter limiter = new(allow: true);
            RateLimitFilter filter = MakeFilter(limiter, 5, TimeSpan.FromMinutes(1));

            await Invoke(filter, MakeContext(ip: "203.0.113.7", path: "/api/auth/login"));

            Assert.Equal("rl:ip:203.0.113.7:/api/auth/login", limiter.LastKey);
        }

        [Theory]
        [InlineData("/api/auth/Login")]
        [InlineData("/API/AUTH/LOGIN")]
        [InlineData("/api/auth/login/")]
        [InlineData("/api/auth/login//")]
        public async Task PathVariants_ShareTheCanonicalBucket(string variant)
        {
            CapturingLimiter limiter = new(allow: true);
            RateLimitFilter filter = MakeFilter(limiter, 5, TimeSpan.FromMinutes(1));

            await Invoke(filter, MakeContext(ip: "203.0.113.7", path: variant));

            Assert.Equal("rl:ip:203.0.113.7:/api/auth/login", limiter.LastKey);
        }

        [Fact]
        public async Task PathCaseVariants_CannotBypassTheLimit()
        {
            RateLimiter limiter = new(new MemoryCache(new MemoryCacheOptions()));
            RateLimitFilter filter = MakeFilter(limiter, 2, TimeSpan.FromMinutes(1));

            Assert.True(await Invoke(filter, MakeContext(path: "/api/auth/login")));
            Assert.True(await Invoke(filter, MakeContext(path: "/api/auth/login")));

            // Le routage atteint la même action : le compteur doit être le même.
            Assert.False(await Invoke(filter, MakeContext(path: "/api/Auth/LOGIN")));
            Assert.False(await Invoke(filter, MakeContext(path: "/api/auth/login/")));
        }

        [Fact]
        public void BucketPath_RootStaysRoot()
        {
            Assert.Equal("/", RateLimitFilter.BucketPath(new PathString("/")));
            Assert.Equal("/", RateLimitFilter.BucketPath(PathString.Empty));
        }

        [Fact]
        public async Task ForwardsConfiguredLimitAndWindow()
        {
            CapturingLimiter limiter = new(allow: true);
            TimeSpan window = TimeSpan.FromSeconds(30);
            RateLimitFilter filter = MakeFilter(limiter, 9, window);

            await Invoke(filter, MakeContext());

            Assert.Equal(9, limiter.LastLimit);
            Assert.Equal(window, limiter.LastWindow);
        }

        [Theory]
        [InlineData("Production")]
        [InlineData("Staging")]
        public async Task NonDevelopmentEnvironment_KeepsConfiguredLimit(string environmentName)
        {
            CapturingLimiter limiter = new(allow: true);
            RateLimitFilter filter = MakeFilter(limiter, 3, TimeSpan.FromMinutes(1), environmentName);

            await Invoke(filter, MakeContext());

            Assert.Equal(3, limiter.LastLimit);
        }

        [Fact]
        public async Task DevelopmentEnvironment_MultipliesLimit()
        {
            CapturingLimiter limiter = new(allow: true);
            RateLimitFilter filter = MakeFilter(limiter, 3, TimeSpan.FromMinutes(1), Environments.Development);

            await Invoke(filter, MakeContext());

            Assert.Equal(3 * RateLimitFilter.DevelopmentMultiplier, limiter.LastLimit);
        }

        private sealed class FakeHostEnvironment : IHostEnvironment
        {
            public FakeHostEnvironment(string environmentName) => EnvironmentName = environmentName;

            public string EnvironmentName { get; set; }
            public string ApplicationName { get; set; } = "tests";
            public string ContentRootPath { get; set; } = string.Empty;
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        private sealed class CapturingLimiter : IRateLimiter
        {
            private readonly bool _allow;
            public CapturingLimiter(bool allow) => _allow = allow;

            public string? LastKey { get; private set; }
            public int LastLimit { get; private set; }
            public TimeSpan LastWindow { get; private set; }

            public bool IsAllowed(string key, int limit, TimeSpan window)
            {
                LastKey = key;
                LastLimit = limit;
                LastWindow = window;
                return _allow;
            }
        }
    }
}
