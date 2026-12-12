using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class TopicTranslationService : ITopicTranslationService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogger _auditLogger;

        public TopicTranslationService(AppDbContext context, IAuditLogger auditLogger)
        {
            _context = context;
            _auditLogger = auditLogger;
        }

        public async Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int topicId, string targetSlug)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            // Source et cible bornées par la règle de visibilité : on ne lie (ni ne révèle) jamais
            // le brouillon d'un tiers à un groupe de traduction.
            IQueryable<Topic> visible = _context.Topics
                .Where(ContentVisibility.Topics(ContentViewer.Of(actorId, actorRole)));

            Topic? topic = await visible.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.NotFound("Topic introuvable.");

            if (!TopicService.CanMutate(topic.AuthorId, actorId, actorRole) &&
                Roles.Rank(actorRole) < Roles.Rank(Roles.Moddeur))
                return ServiceResult.Fail("Action non autorisée.");

            string? slug = targetSlug?.Trim();
            if (string.IsNullOrEmpty(slug))
                return ServiceResult.Fail("Slug cible requis.");

            Topic? target = await visible.FirstOrDefaultAsync(t => t.Slug == slug);
            if (target == null)
                return ServiceResult.NotFound("Topic cible introuvable.");

            if (target.Id == topic.Id)
                return ServiceResult.Fail("Un topic ne peut pas être lié à lui-même.");

            if (string.Equals(topic.Language, target.Language, StringComparison.OrdinalIgnoreCase))
                return ServiceResult.Fail("Impossible de lier deux topics de la même langue.");

            Guid group = target.TranslationGroupId ?? topic.TranslationGroupId ?? Guid.NewGuid();
            topic.TranslationGroupId = group;
            target.TranslationGroupId = group;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_TRANSLATION_LINKED", actorId,
                $"Topic #{topic.Id} '{topic.Slug}' lié à #{target.Id} '{target.Slug}' (groupe {group}).");

            return ServiceResult.Ok("Traduction liée.");
        }

        public async Task<IReadOnlyList<TopicTranslationLink>> GetTopicTranslations(Guid? groupId, int selfId)
        {
            if (groupId is not { } group)
                return Array.Empty<TopicTranslationLink>();

            // Variantes exposées sur une page partagée : règle de visibilité d'un anonyme.
            return await _context.Topics
                .AsNoTracking()
                .Where(ContentVisibility.Topics(ContentViewer.Anonymous))
                .Where(t => t.TranslationGroupId == group && t.Id != selfId)
                .Select(t => new TopicTranslationLink(t.Language, t.Slug, t.Title))
                .ToListAsync();
        }
    }
}
