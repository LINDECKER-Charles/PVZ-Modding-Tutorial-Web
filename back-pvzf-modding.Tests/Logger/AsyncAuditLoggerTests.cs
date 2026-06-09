using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Worker;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BoilerplateJWT.Tests.Logger
{
    /// <summary>
    /// Tests d'<see cref="AsyncAuditLogger"/> : capture des métadonnées HTTP au moment de l'appel
    /// (HttpContext encore vivant), mise en file d'un work item, et délégation au logger résolu
    /// dans le scope au moment de l'exécution.
    /// </summary>
    public class AsyncAuditLoggerTests
    {
        private sealed class RecordingAuditLogger : IAuditLogger
        {
            public List<AuditLogEntry> Entries { get; } = new();
            public Task LogAsync(string action, int? userId, string message) => throw new NotSupportedException();
            public Task LogAsync(AuditLogEntry entry)
            {
                Entries.Add(entry);
                return Task.CompletedTask;
            }
        }

        private static (IServiceScopeFactory factory, RecordingAuditLogger sink) BuildScopeFactory()
        {
            RecordingAuditLogger sink = new();
            ServiceCollection services = new();
            services.AddSingleton<IAuditLogger>(sink);
            ServiceProvider provider = services.BuildServiceProvider();
            return (provider.GetRequiredService<IServiceScopeFactory>(), sink);
        }

        [Fact]
        public async Task Log_EnqueuesWorkItem_AndDelegatesToScopedLogger()
        {
            BackgroundTaskQueue queue = new();
            (IServiceScopeFactory factory, RecordingAuditLogger sink) = BuildScopeFactory();

            HttpContextAccessor accessor = new();
            DefaultHttpContext ctx = new();
            ctx.Request.Method = "DELETE";
            ctx.Request.Path = "/api/del";
            accessor.HttpContext = ctx;

            AsyncAuditLogger logger = new(queue, factory, accessor);
            logger.Log("ACT", 9, "async");

            // Le work item est en file ; on le consomme et l'exécute comme le ferait le worker.
            Func<CancellationToken, Task> work = await queue.DequeueAsync(CancellationToken.None);
            await work(CancellationToken.None);

            AuditLogEntry entry = Assert.Single(sink.Entries);
            Assert.Equal("ACT", entry.Action);
            Assert.Equal(9, entry.UserId);
            Assert.Equal("DELETE", entry.Method); // métadonnées HTTP capturées à l'appel
            Assert.Equal("/api/del", entry.Path);
        }

        [Fact]
        public void Log_WithoutHttpContext_DoesNotThrow_AndEnqueues()
        {
            BackgroundTaskQueue queue = new();
            (IServiceScopeFactory factory, _) = BuildScopeFactory();

            AsyncAuditLogger logger = new(queue, factory, httpContextAccessor: null);
            logger.Log("ACT", null, "no-ctx");

            // Un item a bien été mis en file (consommable sans blocage).
            Assert.True(queue.DequeueAsync(CancellationToken.None).IsCompleted);
        }
    }
}
