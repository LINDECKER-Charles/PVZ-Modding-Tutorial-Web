using System.ComponentModel;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Stats;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>Statistiques agrégées du back-office (aucune donnée personnelle).</summary>
    [McpServerToolType]
    public sealed class AnalyticsTools(McpResponder responder, IAdminStatsService stats)
    {
        [McpServerTool(Name = "analytics_overview", Title = "Site KPIs", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Returns site KPIs (members, content, reports…) and member distributions by role, status and language.")]
        [McpScope(McpScopes.AnalyticsRead)]
        public async Task<CallToolResult> Overview(CancellationToken ct) =>
            responder.Data(new
            {
                overview = await stats.GetOverviewAsync(ct),
                distributions = await stats.GetDistributionsAsync(ct),
            });

        [McpServerTool(Name = "analytics_trends", Title = "Activity trends", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Returns daily series (UTC) over the last N days: sign-ups, content created, reports opened vs resolved.")]
        [McpScope(McpScopes.AnalyticsRead)]
        public async Task<CallToolResult> Trends(
            [Description("Number of days, 1-90 (default 30).")] int days = 30,
            CancellationToken ct = default)
        {
            int window = Math.Clamp(days, 1, 90);
            return responder.Data(new
            {
                days = window,
                signups = await stats.GetSignupsAsync(window, ct),
                content = await stats.GetContentTrendAsync(window, ct),
                reports = await stats.GetReportsTrendAsync(window, ct),
            });
        }
    }
}
