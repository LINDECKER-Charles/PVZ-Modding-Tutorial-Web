using System.Security.Claims;
using BoilerplateJWT.Infrastructure.Services.External.Logger;

namespace BoilerplateJWT.API_Layer.Middleware
{
    public class AuditLogMiddleware
    {
        private static readonly HashSet<string> IgnoredMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            "GET", "HEAD", "OPTIONS"
        };

        private static readonly string[] IgnoredPathPrefixes =
        {
            "/api/hubs/",
            "/api/donation/webhook"
        };

        private readonly RequestDelegate _next;

        public AuditLogMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public const string AuditUserIdKey = "AuditUserId";

        public async Task Invoke(HttpContext context, IAuditLogger auditLogger)
        {
            await _next(context);

            if (!ShouldLog(context)) return;

            int? userId = ResolveUserId(context);
            string action = $"HTTP_{context.Request.Method.ToUpperInvariant()}";

            try
            {
                await auditLogger.LogAsync(action, userId, string.Empty);
            }
            catch
            {
                // Logging ne doit jamais faire échouer une requête applicative.
            }
        }

        private static int? ResolveUserId(HttpContext context)
        {
            if (context.Items.TryGetValue(AuditUserIdKey, out object? raw) && raw is int id)
                return id;

            string? claim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out int parsed) ? parsed : null;
        }

        private static bool ShouldLog(HttpContext context)
        {
            if (IgnoredMethods.Contains(context.Request.Method)) return false;

            string? path = context.Request.Path.Value;
            if (string.IsNullOrEmpty(path)) return false;

            foreach (string prefix in IgnoredPathPrefixes)
            {
                if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }
    }
}
