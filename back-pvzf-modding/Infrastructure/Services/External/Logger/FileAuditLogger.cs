using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public class FileAuditLogger : IAuditLogger
    {
        private static readonly HashSet<string> IgnoredMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            "GET", "HEAD", "OPTIONS"
        };

        private readonly string _logBasePath;
        private readonly IHttpContextAccessor? _httpContextAccessor;
        private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false
        };

        public FileAuditLogger(string logBasePath, IHttpContextAccessor? httpContextAccessor = null)
        {
            _logBasePath = logBasePath;
            _httpContextAccessor = httpContextAccessor;
        }

        public Task LogAsync(string action, int? userId, string message)
        {
            AuditLogEntry entry = BuildEntry(action, userId, message, _httpContextAccessor?.HttpContext);
            return LogAsync(entry);
        }

        public async Task LogAsync(AuditLogEntry entry)
        {
            if (!string.IsNullOrEmpty(entry.Method) && IgnoredMethods.Contains(entry.Method))
                return;

            if (entry.Ts == default) entry.Ts = DateTime.UtcNow;

            string line = JsonSerializer.Serialize(entry, JsonOptions);

            Directory.CreateDirectory(_logBasePath);
            string logFilePath = Path.Combine(_logBasePath, $"audit-{DateTime.UtcNow:yyyy-MM-dd}.jsonl");

            await _lock.WaitAsync();
            try
            {
                await File.AppendAllTextAsync(
                    logFilePath,
                    line + Environment.NewLine
                );
            }
            finally
            {
                _lock.Release();
            }
        }

        public static AuditLogEntry BuildEntry(string action, int? userId, string? message, HttpContext? ctx)
        {
            return new AuditLogEntry
            {
                Ts = DateTime.UtcNow,
                Action = action,
                UserId = userId,
                Method = ctx?.Request.Method,
                Path = ctx?.Request.Path.Value,
                Status = ctx?.Response.HasStarted == true ? ctx.Response.StatusCode : (int?)null,
                Ip = ctx?.Connection.RemoteIpAddress?.ToString(),
                Ua = Truncate(ctx?.Request.Headers.UserAgent.ToString(), 500),
                Message = string.IsNullOrEmpty(message) ? null : message
            };
        }

        private static string? Truncate(string? value, int max)
        {
            if (string.IsNullOrEmpty(value)) return null;
            return value.Length <= max ? value : value.Substring(0, max);
        }
    }
}
