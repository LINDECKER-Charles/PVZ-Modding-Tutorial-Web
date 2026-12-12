using System.ComponentModel;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.Application.Moderation;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using IReportService = BoilerplateJWT.Infrastructure.Services.Application.Forum.IReportService;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>
    /// Modération : file des signalements, brouillons à relire, résolution et masquage de contenu.
    /// Hiérarchie (<c>CanActOn</c>) et audit métier restent appliqués par les services.
    /// </summary>
    [McpServerToolType]
    public sealed class ModerationTools(
        IMcpCallerAccessor callers,
        McpResponder responder,
        IReportService reports,
        IAdminContentService adminContent,
        IModerationService moderation)
    {
        public enum ReportDecision { Resolve, Reject }

        [McpServerTool(Name = "moderation_list_reports", Title = "List reports", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Lists member reports (topics, comments, private messages), newest first, with an excerpt and a link.")]
        [McpScope(McpScopes.ModerationRead)]
        public async Task<CallToolResult> ListReports(
            [Description("open, resolved or rejected; omit for all.")] ReportStatus? status = ReportStatus.Open,
            [Description("topic, comment or message; omit for all.")] ReportTargetType? targetType = null,
            [Description("Page number (from 1).")] int page = 1,
            [Description("Page size, 1-50 (default 20).")] int pageSize = 20) =>
            responder.Data(await reports.GetReports(Math.Max(1, page), Math.Clamp(pageSize, 1, 50), status, targetType));

        [McpServerTool(Name = "moderation_review_queue", Title = "Drafts awaiting review", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Returns the editorial review queue: drafts (lessons and topics) written by other members, and team drafts.")]
        [McpScope(McpScopes.ModerationRead)]
        public async Task<CallToolResult> ReviewQueue() =>
            responder.Data(await adminContent.GetModerationDashboard(callers.Caller.OwnerId));

        [McpServerTool(Name = "moderation_resolve_report", Title = "Resolve a report", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Closes an open report: 'resolve' (action taken) or 'reject' (no action), with an optional moderation note.")]
        [McpScope(McpScopes.ModerationWrite)]
        public async Task<CallToolResult> ResolveReport(
            [Description("Report id.")] int reportId,
            [Description("resolve or reject.")] ReportDecision decision,
            [Description("Optional moderation note.")] string? note = null) =>
            responder.FromService(await reports.ResolveReport(
                callers.Caller.OwnerId, reportId, approved: decision == ReportDecision.Resolve, note));

        [McpServerTool(Name = "moderation_set_topic_hidden", Title = "Hide / unhide a topic", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Hides a topic from the public (reversible, distinct from deletion) or makes it visible again.")]
        [McpScope(McpScopes.ModerationWrite)]
        public async Task<CallToolResult> SetTopicHidden(
            [Description("Topic id.")] int topicId,
            [Description("true to hide, false to unhide.")] bool hidden,
            [Description("Reason shown to moderators (when hiding).")] string? reason = null)
        {
            McpCaller caller = callers.Caller;
            return responder.FromService(hidden
                ? await moderation.HideTopic(caller.OwnerId, caller.OwnerRole, topicId, reason)
                : await moderation.UnhideTopic(caller.OwnerId, caller.OwnerRole, topicId));
        }

        [McpServerTool(Name = "moderation_set_comment_hidden", Title = "Hide / unhide a comment", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Hides a comment from the public (reversible) or makes it visible again.")]
        [McpScope(McpScopes.ModerationWrite)]
        public async Task<CallToolResult> SetCommentHidden(
            [Description("Comment id.")] int commentId,
            [Description("true to hide, false to unhide.")] bool hidden,
            [Description("Reason shown to moderators (when hiding).")] string? reason = null)
        {
            McpCaller caller = callers.Caller;
            return responder.FromService(hidden
                ? await moderation.HideComment(caller.OwnerId, caller.OwnerRole, commentId, reason)
                : await moderation.UnhideComment(caller.OwnerId, caller.OwnerRole, commentId));
        }
    }
}
