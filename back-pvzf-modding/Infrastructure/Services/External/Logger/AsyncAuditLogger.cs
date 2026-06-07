using BoilerplateJWT.Infrastructure.Services.External.Worker;
using Microsoft.AspNetCore.Http;

namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public class AsyncAuditLogger : IAsyncAuditLogger
    {
        private readonly IBackgroundTaskQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHttpContextAccessor? _httpContextAccessor;

        public AsyncAuditLogger(
            IBackgroundTaskQueue queue,
            IServiceScopeFactory scopeFactory,
            IHttpContextAccessor? httpContextAccessor = null)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
            _httpContextAccessor = httpContextAccessor;
        }

        public void Log(string action, int? userId, string message)
        {
            // Capture HTTP metadata NOW while HttpContext is alive.
            AuditLogEntry entry = FileAuditLogger.BuildEntry(
                action,
                userId,
                message,
                _httpContextAccessor?.HttpContext
            );

            _queue.Enqueue(async token =>
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                IAuditLogger logger = scope.ServiceProvider.GetRequiredService<IAuditLogger>();
                await logger.LogAsync(entry);
            });
        }
    }
}
