using System.Text.Json;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.API_Layer.Mcp
{
    /// <summary>
    /// Porte d'entrée de <c>/api/mcp</c>, exécutée avant CORS et l'authentification du site :
    /// <list type="number">
    ///   <item>kill switch <c>Mcp:Enabled</c> (404) ;</item>
    ///   <item>validation d'<c>Origin</c> (anti DNS-rebinding, 403) — exigence de la spec Streamable HTTP ;</item>
    ///   <item>plafond de taille du corps (413) ;</item>
    ///   <item>authentification par jeton MCP UNIQUEMENT (401), échecs bornés par IP (429) ;</item>
    ///   <item>limitation de débit par jeton (429).</item>
    /// </list>
    /// Le principal MCP remplace tout principal issu du cookie de session.
    /// </summary>
    public sealed class McpGatewayMiddleware(RequestDelegate next)
    {
        private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

        public async Task InvokeAsync(
            HttpContext context,
            IOptionsMonitor<McpOptions> optionsMonitor,
            IRateLimiter rateLimiter,
            IAuditLogger auditLogger)
        {
            McpOptions options = optionsMonitor.CurrentValue;

            if (!options.Enabled)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            string? origin = context.Request.Headers.Origin;
            if (!string.IsNullOrEmpty(origin) && !IsAllowedOrigin(origin, options))
            {
                await WriteErrorAsync(context, StatusCodes.Status403Forbidden, "Origin not allowed.");
                return;
            }

            if (context.Request.ContentLength > options.MaxRequestBodyBytes)
            {
                await WriteErrorAsync(context, StatusCodes.Status413PayloadTooLarge, "Request body too large.");
                return;
            }
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } bodyLimit)
                bodyLimit.MaxRequestBodySize = options.MaxRequestBodyBytes;

            string ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            AuthenticateResult auth = await context.AuthenticateAsync(McpCaller.AuthenticationScheme);
            McpCaller? caller = auth.Succeeded ? McpCaller.FromPrincipal(auth.Principal) : null;

            if (caller == null)
            {
                if (!rateLimiter.IsAllowed($"mcp:authfail:{ip}", options.AuthFailuresPerMinute, Window))
                {
                    await WriteRateLimitedAsync(context);
                    return;
                }

                McpAuthenticationResult? detail =
                    context.Items[McpTokenAuthenticationHandler.ResultItemKey] as McpAuthenticationResult;
                await SafeAuditAsync(auditLogger, McpAudit.AuthFailed, null, FailureMessage(detail));

                await context.ChallengeAsync(McpCaller.AuthenticationScheme);
                await WriteErrorAsync(context, StatusCodes.Status401Unauthorized, "Invalid or missing MCP access token.");
                return;
            }

            if (!rateLimiter.IsAllowed($"mcp:req:{caller.TokenId}", options.RequestsPerMinute, Window))
            {
                await SafeAuditAsync(auditLogger, McpAudit.RateLimited, caller.OwnerId,
                    $"{McpAudit.TokenTag(caller.TokenId)}limit={options.RequestsPerMinute}/min");
                await WriteRateLimitedAsync(context);
                return;
            }

            context.User = auth.Principal!;
            await next(context);
        }

        private static bool IsAllowedOrigin(string origin, McpOptions options) =>
            options.AllowedOrigins.Any(o =>
                !string.IsNullOrWhiteSpace(o) &&
                string.Equals(o.Trim().TrimEnd('/'), origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));

        private static string FailureMessage(McpAuthenticationResult? detail)
        {
            McpAuthFailure failure = detail?.Failure ?? McpAuthFailure.Missing;
            string reason = failure.ToString().ToLowerInvariant();
            return detail?.TokenId is { } tokenId
                ? $"{McpAudit.TokenTag(tokenId)}reason={reason}"
                : $"reason={reason}";
        }

        private static async Task WriteRateLimitedAsync(HttpContext context)
        {
            context.Response.Headers.RetryAfter = "60";
            await WriteErrorAsync(context, StatusCodes.Status429TooManyRequests, "Too many requests; retry later.");
        }

        /// <summary>Corps d'erreur au format JSON-RPC (id nul : la requête n'a pas été lue).</summary>
        private static Task WriteErrorAsync(HttpContext context, int status, string message)
        {
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            string body = JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                id = (string?)null,
                error = new { code = -32000, message },
            });
            return context.Response.WriteAsync(body);
        }

        private static async Task SafeAuditAsync(IAuditLogger auditLogger, string action, int? userId, string message)
        {
            try
            {
                await auditLogger.LogAsync(action, userId, message);
            }
            catch
            {
                // L'audit ne doit jamais faire échouer la requête.
            }
        }
    }
}
