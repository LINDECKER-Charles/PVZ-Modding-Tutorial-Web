using System.Security.Claims;
using BoilerplateJWT.API_Layer.Middleware;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers
{
    /// <summary>
    /// Couvre <see cref="AuditLogMiddleware"/> : log des mutations (non GET/HEAD/OPTIONS),
    /// exclusion des chemins hub/webhook, résolution de l'userId (Items prioritaire sur claim),
    /// et résilience (un échec du logger ne casse pas la requête).
    /// </summary>
    public sealed class AuditLogMiddlewareTests
    {
        private static DefaultHttpContext Context(string method, string path, int? claimUserId = null, int? itemUserId = null)
        {
            DefaultHttpContext ctx = new();
            ctx.Request.Method = method;
            ctx.Request.Path = path;
            if (claimUserId.HasValue)
                ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, claimUserId.Value.ToString()) }, "test"));
            if (itemUserId.HasValue)
                ctx.Items[AuditLogMiddleware.AuditUserIdKey] = itemUserId.Value;
            return ctx;
        }

        private static async Task Run(DefaultHttpContext ctx, IAuditLogger logger)
        {
            AuditLogMiddleware mw = new(_ => Task.CompletedTask);
            await mw.Invoke(ctx, logger);
        }

        [Fact]
        public async Task Post_Logged_WithActionAndClaimUserId()
        {
            RecordingLogger logger = new();
            await Run(Context("POST", "/api/topics", claimUserId: 42), logger);

            (string action, int? userId, _) = Assert.Single(logger.Entries);
            Assert.Equal("HTTP_POST", action);
            Assert.Equal(42, userId);
        }

        [Theory]
        [InlineData("GET")]
        [InlineData("HEAD")]
        [InlineData("OPTIONS")]
        public async Task SafeMethods_NotLogged(string method)
        {
            RecordingLogger logger = new();
            await Run(Context(method, "/api/topics", claimUserId: 1), logger);
            Assert.Empty(logger.Entries);
        }

        [Theory]
        [InlineData("/api/hubs/notifications")]
        [InlineData("/api/donation/webhook")]
        public async Task IgnoredPaths_NotLogged(string path)
        {
            RecordingLogger logger = new();
            await Run(Context("POST", path), logger);
            Assert.Empty(logger.Entries);
        }

        [Fact]
        public async Task Items_UserId_TakesPrecedenceOverClaim()
        {
            RecordingLogger logger = new();
            await Run(Context("DELETE", "/api/x", claimUserId: 1, itemUserId: 99), logger);

            (_, int? userId, _) = Assert.Single(logger.Entries);
            Assert.Equal(99, userId);
        }

        [Fact]
        public async Task NoIdentity_LogsWithNullUserId()
        {
            RecordingLogger logger = new();
            await Run(Context("PUT", "/api/x"), logger);

            (_, int? userId, _) = Assert.Single(logger.Entries);
            Assert.Null(userId);
        }

        [Fact]
        public async Task MethodCasing_NormalizedToUpper()
        {
            RecordingLogger logger = new();
            await Run(Context("patch", "/api/x"), logger);

            (string action, _, _) = Assert.Single(logger.Entries);
            Assert.Equal("HTTP_PATCH", action);
        }

        [Fact]
        public async Task LoggerThrows_RequestDoesNotFail()
        {
            // Ne doit pas propager.
            await Run(Context("POST", "/api/x", claimUserId: 1), new ThrowingLogger());
        }

        private sealed class RecordingLogger : IAuditLogger
        {
            public List<(string action, int? userId, string message)> Entries { get; } = new();
            public Task LogAsync(string action, int? userId, string message)
            {
                Entries.Add((action, userId, message));
                return Task.CompletedTask;
            }
            public Task LogAsync(AuditLogEntry entry)
            {
                Entries.Add((entry.Action, entry.UserId, entry.Message ?? string.Empty));
                return Task.CompletedTask;
            }
        }

        private sealed class ThrowingLogger : IAuditLogger
        {
            public Task LogAsync(string action, int? userId, string message) =>
                throw new InvalidOperationException("audit sink down");
            public Task LogAsync(AuditLogEntry entry) =>
                throw new InvalidOperationException("audit sink down");
        }
    }
}
