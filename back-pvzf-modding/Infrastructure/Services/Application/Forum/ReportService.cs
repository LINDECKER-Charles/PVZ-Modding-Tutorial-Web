using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class ReportService : IReportService
    {
        private const int ReasonMinLength = 5;
        private const int ReasonMaxLength = 1000;
        private const int ResolutionNoteMaxLength = 500;
        private const int ExcerptMaxLength = 140;

        private readonly AppDbContext _context;
        private readonly IAuditLogger _auditLogger;

        public ReportService(AppDbContext context, IAuditLogger auditLogger)
        {
            _context = context;
            _auditLogger = auditLogger;
        }

        public async Task<ServiceResult> ReportTopic(int reporterId, string? reporterRole, int topicId, string? reason)
        {
            ServiceResult guard = ValidateReporter(reporterRole, reason, out string trimmed);
            if (!guard.Success)
                return guard;

            // Le sujet doit exister et être visible publiquement (ni soft-delete ni brouillon) :
            // on ne signale pas un contenu déjà retiré ou non publié.
            Topic? topic = await _context.Topics
                .AsNoTracking()
                .Where(ContentVisibility.Topics(ContentViewer.Anonymous))
                .FirstOrDefaultAsync(t => t.Id == topicId && !t.IsDeleted);
            if (topic == null)
                return ServiceResult.NotFound("Topic introuvable.");

            return await PersistReport(reporterId, ReportTargetType.Topic, topicId, trimmed,
                "TOPIC_REPORTED", $"Topic #{topicId} '{topic.Slug}' signalé. Motif : {trimmed}");
        }

        public async Task<ServiceResult> ReportComment(int reporterId, string? reporterRole, int commentId, string? reason)
        {
            ServiceResult guard = ValidateReporter(reporterRole, reason, out string trimmed);
            if (!guard.Success)
                return guard;

            // Le commentaire doit exister, ne pas être déjà retiré (soft-delete) et appartenir à
            // un sujet public : un commentaire de brouillon n'est ni signalable ni révélé.
            IQueryable<Topic> publicTopics = _context.Topics.Where(ContentVisibility.Topics(ContentViewer.Anonymous));
            bool exists = await _context.Comments
                .AsNoTracking()
                .AnyAsync(c => c.Id == commentId && !c.IsDeleted && publicTopics.Any(t => t.Id == c.TopicId));
            if (!exists)
                return ServiceResult.NotFound("Commentaire introuvable.");

            return await PersistReport(reporterId, ReportTargetType.Comment, commentId, trimmed,
                "COMMENT_REPORTED", $"Commentaire #{commentId} signalé. Motif : {trimmed}");
        }

        public async Task<ServiceResult> ReportMessage(int reporterId, string? reporterRole, int messageId, string? reason)
        {
            ServiceResult guard = ValidateReporter(reporterRole, reason, out string trimmed);
            if (!guard.Success)
                return guard;

            // Le message doit exister ET le reporter être participant de la conversation :
            // sinon il n'a aucune visibilité légitime dessus (404 indifférencié).
            bool visible = await _context.Messages
                .AsNoTracking()
                .AnyAsync(m => m.Id == messageId
                            && (m.Conversation.ParticipantAId == reporterId
                                || m.Conversation.ParticipantBId == reporterId));
            if (!visible)
                return ServiceResult.Fail("Message introuvable.");

            return await PersistReport(reporterId, ReportTargetType.Message, messageId, trimmed,
                "MESSAGE_REPORTED", $"Message #{messageId} signalé. Motif : {trimmed}");
        }

        public async Task<PagedResult<ReportItem>> GetReports(int page, int pageSize, ReportStatus? status, ReportTargetType? type)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize is <= 0 or > 100 ? 20 : pageSize;
            int offset = (page - 1) * pageSize;

            IQueryable<Report> q = _context.Reports.AsNoTracking();
            if (status.HasValue)
                q = q.Where(r => r.Status == status.Value);
            if (type.HasValue)
                q = q.Where(r => r.TargetType == type.Value);
            q = q.OrderByDescending(r => r.CreatedAt);

            int total = await q.CountAsync();

            // Projection plate de la ligne + auteurs ; le contexte de cible (extrait/lien) est
            // résolu après pagination par type, faute de FK polymorphe traduisible en SQL.
            var rows = await q
                .Skip(offset)
                .Take(pageSize)
                .Select(r => new ReportRow(
                    r.Id,
                    r.TargetType,
                    r.TargetId,
                    new UserPreview(
                        r.ReporterUser.Id, r.ReporterUser.Slug, r.ReporterUser.Username,
                        r.ReporterUser.PdpPath, r.ReporterUser.Role, r.ReporterUser.SupporterSince),
                    r.Reason,
                    r.Status,
                    r.CreatedAt,
                    r.ResolvedAt,
                    r.ResolvedByUser == null
                        ? null
                        : new UserPreview(
                            r.ResolvedByUser.Id, r.ResolvedByUser.Slug, r.ResolvedByUser.Username,
                            r.ResolvedByUser.PdpPath, r.ResolvedByUser.Role, r.ResolvedByUser.SupporterSince)))
                .ToListAsync();

            IReadOnlyDictionary<int, (string Excerpt, string Link)> topicCtx =
                await LoadTopicContext(rows);
            IReadOnlyDictionary<int, (string Excerpt, string Link)> commentCtx =
                await LoadCommentContext(rows);
            IReadOnlyDictionary<int, (string Excerpt, string Link)> messageCtx =
                await LoadMessageContext(rows);

            List<ReportItem> items = rows.Select(r =>
            {
                (string Excerpt, string Link)? ctx = r.TargetType switch
                {
                    ReportTargetType.Topic => topicCtx.TryGetValue(r.TargetId, out var t) ? t : null,
                    ReportTargetType.Comment => commentCtx.TryGetValue(r.TargetId, out var c) ? c : null,
                    ReportTargetType.Message => messageCtx.TryGetValue(r.TargetId, out var m) ? m : null,
                    _ => null
                };

                return new ReportItem(
                    r.Id, r.TargetType, r.TargetId,
                    ctx?.Excerpt, ctx?.Link,
                    r.Reporter, r.Reason, r.Status, r.CreatedAt, r.ResolvedAt, r.ResolvedBy);
            }).ToList();

            return new PagedResult<ReportItem>(items, total, pageSize, offset);
        }

        public async Task<ServiceResult> ResolveReport(int moderatorId, int reportId, bool approved, string? note)
        {
            Report? report = await _context.Reports.FirstOrDefaultAsync(r => r.Id == reportId);
            if (report == null)
                return ServiceResult.Fail("Signalement introuvable.");

            // Idempotence : un signalement déjà tranché ne se retraite pas (évite l'écrasement
            // d'une décision/audit antérieurs et les courses entre modérateurs).
            if (report.Status != ReportStatus.Open)
                return ServiceResult.Fail("Signalement déjà traité.");

            string? trimmedNote = note?.Trim();
            if (string.IsNullOrEmpty(trimmedNote))
                trimmedNote = null;
            else if (trimmedNote.Length > ResolutionNoteMaxLength)
                return ServiceResult.Fail($"La note ne peut pas dépasser {ResolutionNoteMaxLength} caractères.");

            report.Status = approved ? ReportStatus.Resolved : ReportStatus.Rejected;
            report.ResolvedAt = DateTime.UtcNow;
            report.ResolvedByUserId = moderatorId;
            report.ResolutionNote = trimmedNote;
            await _context.SaveChangesAsync();

            string action = approved ? "REPORT_RESOLVED" : "REPORT_REJECTED";
            await _auditLogger.LogAsync(action, moderatorId,
                $"Signalement #{reportId} ({report.TargetType} #{report.TargetId}) "
                + (approved ? "résolu" : "rejeté") + (trimmedNote == null ? "." : $". Note : {trimmedNote}"));

            return ServiceResult.Ok(approved ? "Signalement résolu." : "Signalement rejeté.");
        }

        // ---------- Helpers ----------

        private static ServiceResult ValidateReporter(string? reporterRole, string? reason, out string trimmed)
        {
            trimmed = (reason ?? string.Empty).Trim();

            if (reporterRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");
            if (trimmed.Length < ReasonMinLength)
                return ServiceResult.Fail($"Le motif doit contenir au moins {ReasonMinLength} caractères.");
            if (trimmed.Length > ReasonMaxLength)
                return ServiceResult.Fail($"Le motif ne peut pas dépasser {ReasonMaxLength} caractères.");

            return ServiceResult.Ok(string.Empty);
        }

        private async Task<ServiceResult> PersistReport(
            int reporterId, ReportTargetType targetType, int targetId, string reason,
            string auditAction, string auditMessage)
        {
            // Anti-doublon : un signalement ouvert du même reporter sur la même cible suffit.
            // Idempotent côté appelant (succès) pour ne pas révéler l'historique de signalement.
            bool alreadyOpen = await _context.Reports
                .AnyAsync(r => r.TargetType == targetType
                            && r.TargetId == targetId
                            && r.ReporterUserId == reporterId
                            && r.Status == ReportStatus.Open);
            if (alreadyOpen)
                return ServiceResult.Ok("Signalement déjà pris en compte.");

            _context.Reports.Add(new Report
            {
                ReporterUserId = reporterId,
                TargetType = targetType,
                TargetId = targetId,
                Reason = reason,
                Status = ReportStatus.Open,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(auditAction, reporterId, auditMessage);

            return ServiceResult.Ok("Signalement envoyé.");
        }

        private static string Truncate(string value)
        {
            string v = value.Trim();
            return v.Length <= ExcerptMaxLength ? v : v[..ExcerptMaxLength].TrimEnd() + "…";
        }

        private async Task<IReadOnlyDictionary<int, (string Excerpt, string Link)>> LoadTopicContext(List<ReportRow> rows)
        {
            int[] ids = rows.Where(r => r.TargetType == ReportTargetType.Topic).Select(r => r.TargetId).Distinct().ToArray();
            if (ids.Length == 0)
                return EmptyContext;

            var data = await _context.Topics.AsNoTracking()
                .Where(t => ids.Contains(t.Id))
                .Select(t => new { t.Id, t.Title, t.Slug })
                .ToListAsync();

            return data.ToDictionary(t => t.Id, t => (Truncate(t.Title), t.Slug));
        }

        private async Task<IReadOnlyDictionary<int, (string Excerpt, string Link)>> LoadCommentContext(List<ReportRow> rows)
        {
            int[] ids = rows.Where(r => r.TargetType == ReportTargetType.Comment).Select(r => r.TargetId).Distinct().ToArray();
            if (ids.Length == 0)
                return EmptyContext;

            var data = await _context.Comments.AsNoTracking()
                .Where(c => ids.Contains(c.Id))
                .Select(c => new { c.Id, c.BodyMarkdown, c.IsDeleted, TopicSlug = c.Topic.Slug })
                .ToListAsync();

            return data.ToDictionary(
                c => c.Id,
                c => (c.IsDeleted ? "[supprimé]" : Truncate(c.BodyMarkdown), $"{c.TopicSlug}#comment-{c.Id}"));
        }

        private async Task<IReadOnlyDictionary<int, (string Excerpt, string Link)>> LoadMessageContext(List<ReportRow> rows)
        {
            int[] ids = rows.Where(r => r.TargetType == ReportTargetType.Message).Select(r => r.TargetId).Distinct().ToArray();
            if (ids.Length == 0)
                return EmptyContext;

            var data = await _context.Messages.AsNoTracking()
                .Where(m => ids.Contains(m.Id))
                .Select(m => new { m.Id, m.Type, m.Body, m.ConversationId })
                .ToListAsync();

            return data.ToDictionary(
                m => m.Id,
                m => (m.Type == Domain.Entities.Users.MessageType.Image ? "[image]" : Truncate(m.Body),
                      m.ConversationId.ToString()));
        }

        private static readonly IReadOnlyDictionary<int, (string Excerpt, string Link)> EmptyContext =
            new Dictionary<int, (string, string)>();

        private sealed record ReportRow(
            int Id,
            ReportTargetType TargetType,
            int TargetId,
            UserPreview Reporter,
            string Reason,
            ReportStatus Status,
            DateTime CreatedAt,
            DateTime? ResolvedAt,
            UserPreview? ResolvedBy);
    }
}
