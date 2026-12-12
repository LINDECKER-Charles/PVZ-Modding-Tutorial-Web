using System.ComponentModel;
using System.Text.RegularExpressions;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>
    /// Lecture du journal d'audit, avec la même règle de visibilité que l'admin (trace des SUPER_ADMIN
    /// masquée aux autres). IP et user-agent ne sont pas renvoyés et les adresses e-mail que
    /// certains messages historiques contiennent sont masquées (minimisation).
    /// </summary>
    [McpServerToolType]
    public sealed partial class AuditTools(
        IMcpCallerAccessor callers,
        McpResponder responder,
        IAuditLogReader auditLog,
        IAdminUserService adminUsers)
    {
        [McpServerTool(Name = "audit_query", Title = "Query the audit log", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Searches the audit log (newest first) by action (e.g. LESSON_PUBLISHED, MCP_TOOL_CALL), user id and " +
                     "time window (ISO 8601, UTC). IP addresses and user agents are not returned; e-mail addresses are masked.")]
        [McpScope(McpScopes.AuditRead)]
        public async Task<CallToolResult> Query(
            [Description("Exact action name.")] string? action = null,
            [Description("Acting user id.")] int? userId = null,
            [Description("Start of the window (UTC).")] DateTime? from = null,
            [Description("End of the window (UTC).")] DateTime? to = null,
            [Description("Page size, 1-100 (default 50).")] int limit = 50,
            [Description("Number of entries to skip.")] int offset = 0,
            CancellationToken ct = default)
        {
            AuditLogScope scope = await AuditLogVisibility.ResolveAsync(adminUsers, callers.Caller.OwnerRole, userId, ct);
            if (scope.Forbidden)
                return responder.Error("This user's audit trail is not visible to this token.");

            (int l, int o) = McpPaging.Clamp(limit, offset);
            AuditLogPage page = await auditLog.QueryAsync(new AuditLogQuery
            {
                Action = action,
                UserId = userId,
                From = from,
                To = to,
                Limit = l,
                Offset = o,
                ExcludeUserIds = scope.ExcludedUserIds,
            }, ct);

            return responder.Data(new
            {
                entries = page.Entries
                    .Select(e => new { e.Ts, e.Action, e.UserId, e.Method, e.Path, e.Status, Message = RedactEmails(e.Message) })
                    .ToList(),
                page.HasMore,
            });
        }

        private static string? RedactEmails(string? message) =>
            message == null ? null : EmailPattern().Replace(message, "[email]");

        [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant)]
        private static partial Regex EmailPattern();
    }
}
