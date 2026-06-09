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

        private readonly AppDbContext _context;
        private readonly IAuditLogger _auditLogger;

        public ReportService(AppDbContext context, IAuditLogger auditLogger)
        {
            _context = context;
            _auditLogger = auditLogger;
        }

        public async Task<ServiceResult> ReportTopic(int reporterId, string? reporterRole, int topicId, string? reason)
        {
            if (reporterRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            string trimmed = (reason ?? string.Empty).Trim();
            if (trimmed.Length < ReasonMinLength)
                return ServiceResult.Fail($"Le motif doit contenir au moins {ReasonMinLength} caractères.");
            if (trimmed.Length > ReasonMaxLength)
                return ServiceResult.Fail($"Le motif ne peut pas dépasser {ReasonMaxLength} caractères.");

            // Le sujet doit exister et être visible publiquement (ni soft-delete ni brouillon) :
            // on ne signale pas un contenu déjà retiré ou non publié.
            Topic? topic = await _context.Topics
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == topicId && !t.IsDeleted && t.Status == TopicStatus.Published);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            // Anti-doublon : un signalement ouvert du même reporter sur le même topic suffit.
            // Idempotent côté appelant (succès) pour ne pas révéler l'historique de signalement.
            bool alreadyOpen = await _context.TopicReports
                .AnyAsync(r => r.TopicId == topicId
                            && r.ReporterId == reporterId
                            && r.Status == ReportStatus.Open);
            if (alreadyOpen)
                return ServiceResult.Ok("Signalement déjà pris en compte.");

            _context.TopicReports.Add(new TopicReport
            {
                ReporterId = reporterId,
                TopicId = topicId,
                Reason = trimmed,
                Status = ReportStatus.Open,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_REPORTED", reporterId,
                $"Topic #{topicId} '{topic.Slug}' signalé. Motif : {trimmed}");

            return ServiceResult.Ok("Signalement envoyé.");
        }

        public async Task<PagedResult<TopicReportItem>> GetOpenReports(int page, int pageSize)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize is <= 0 or > 100 ? 20 : pageSize;
            int offset = (page - 1) * pageSize;

            IQueryable<TopicReport> q = _context.TopicReports
                .AsNoTracking()
                .Where(r => r.Status == ReportStatus.Open)
                .OrderByDescending(r => r.CreatedAt);

            int total = await q.CountAsync();

            List<TopicReportItem> items = await q
                .Skip(offset)
                .Take(pageSize)
                .Select(r => new TopicReportItem(
                    r.Id,
                    r.TopicId,
                    r.Topic.Slug,
                    r.Topic.Title,
                    new UserPreview(
                        r.Topic.Author.Id, r.Topic.Author.Slug, r.Topic.Author.Username,
                        r.Topic.Author.PdpPath, r.Topic.Author.Role, r.Topic.Author.SupporterSince),
                    new UserPreview(
                        r.Reporter.Id, r.Reporter.Slug, r.Reporter.Username,
                        r.Reporter.PdpPath, r.Reporter.Role, r.Reporter.SupporterSince),
                    r.Reason,
                    r.CreatedAt))
                .ToListAsync();

            return new PagedResult<TopicReportItem>(items, total, pageSize, offset);
        }
    }
}
