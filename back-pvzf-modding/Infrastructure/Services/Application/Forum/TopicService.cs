using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    /// <summary>
    /// Façade <see cref="ITopicService"/> : porte le cycle Create/Update/Delete et délègue
    /// les lectures (<see cref="ITopicQueryService"/>), les actions de cycle de vie
    /// (<see cref="ITopicControlService"/>) et les traductions (<see cref="ITopicTranslationService"/>).
    /// Le contrat public reste inchangé pour les contrôleurs.
    /// </summary>
    public class TopicService : ITopicService
    {
        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IAuditLogger _auditLogger;
        private readonly IFileUploadService _fileUploadService;
        private readonly ITopicQueryService _queryService;
        private readonly ITopicControlService _controlService;
        private readonly ITopicTranslationService _translationService;

        public TopicService(
            AppDbContext context,
            ISlugService slugService,
            IAuditLogger auditLogger,
            IFileUploadService fileUploadService,
            ITopicQueryService queryService,
            ITopicControlService controlService,
            ITopicTranslationService translationService)
        {
            _context = context;
            _slugService = slugService;
            _auditLogger = auditLogger;
            _fileUploadService = fileUploadService;
            _queryService = queryService;
            _controlService = controlService;
            _translationService = translationService;
        }

        public async Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateTopicRequest req)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<string>.Fail("Action non autorisée.");

            if (req.Type == TopicType.Tutorial && Roles.Rank(actorRole) < Roles.Rank(Roles.Moddeur))
                return ServiceResult<string>.Fail("Seuls les modeurs peuvent publier des tutoriels.");

            string title = (req.Title ?? string.Empty).Trim();
            string? validationError = TopicContentValidator.ValidateContent(
                title, req.BodyMarkdown, req.Excerpt, req.Snippets, req.Tags,
                out string body, out string? excerpt);
            if (validationError != null)
                return ServiceResult<string>.Fail(validationError);

            if (req.CategoryId.HasValue &&
                !await _context.Categories.AnyAsync(c => c.Id == req.CategoryId.Value))
                return ServiceResult<string>.Fail("Catégorie introuvable.");

            string slug = await _slugService.GenerateUniqueTopicSlugAsync(title);

            // Langue du contenu : valeur fournie si supportée, sinon préférence de l'auteur,
            // sinon repli. Jamais null. Toujours validée contre la whitelist (cf. spec §5.4).
            string language = SupportedLanguages.Canonical(req.Language)
                ?? await ResolveAuthorLanguage(actorId);

            DateTime now = DateTime.UtcNow;
            Topic topic = new()
            {
                Slug = slug,
                Title = title,
                Type = req.Type,
                Status = req.Publish ? TopicStatus.Published : TopicStatus.Draft,
                BodyMarkdown = body,
                Excerpt = excerpt,
                Language = language,
                AuthorId = actorId,
                CategoryId = req.CategoryId,
                CreatedAt = now,
                LastActivityAt = now
            };

            if (req.Snippets != null)
                topic.CodeSnippets = TopicContentValidator.BuildSnippets(req.Snippets);

            await ApplyTags(topic, req.Tags);

            _context.Topics.Add(topic);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_CREATED", actorId, $"Topic #{topic.Id} '{slug}' créé.");

            return ServiceResult<string>.Ok("Topic créé.", slug);
        }

        public async Task<ServiceResult> Update(int actorId, string? actorRole, int topicId, UpdateTopicRequest req)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            // Brouillon d'un tiers : introuvable (404) plutôt que refusé, pour ne pas révéler son existence.
            // AsSplitQuery : deux collections incluses ; en requête unique, Postgres renverrait
            // leur produit cartésien (extraits x tags lignes) et EF lèverait l'avertissement 20504.
            Topic? topic = await _context.Topics
                .AsSplitQuery()
                .Include(t => t.CodeSnippets)
                .Include(t => t.TopicTags)
                .Where(ContentVisibility.Topics(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(t => t.Id == topicId);

            if (topic == null)
                return ServiceResult.NotFound("Topic introuvable.");

            if (!CanMutate(topic.AuthorId, actorId, actorRole))
                return ServiceResult.Fail("Action non autorisée.");

            string title = req.Title != null ? req.Title.Trim() : topic.Title;
            string body = req.BodyMarkdown ?? topic.BodyMarkdown;
            string? excerpt = req.Excerpt ?? topic.Excerpt;

            string? validationError = TopicContentValidator.ValidateContent(
                title, body, excerpt, req.Snippets, req.Tags,
                out string normalizedBody, out string? normalizedExcerpt);
            if (validationError != null)
                return ServiceResult.Fail(validationError);

            if (req.CategoryId.HasValue &&
                !await _context.Categories.AnyAsync(c => c.Id == req.CategoryId.Value))
                return ServiceResult.Fail("Catégorie introuvable.");

            topic.Title = title;
            topic.BodyMarkdown = normalizedBody;
            topic.Excerpt = normalizedExcerpt;
            if (req.CategoryId.HasValue)
                topic.CategoryId = req.CategoryId;
            if (SupportedLanguages.Canonical(req.Language) is { } updatedLanguage)
                topic.Language = updatedLanguage;

            if (req.Snippets != null)
            {
                _context.CodeSnippets.RemoveRange(topic.CodeSnippets);
                topic.CodeSnippets = TopicContentValidator.BuildSnippets(req.Snippets);
            }

            if (req.Tags != null)
            {
                _context.TopicTags.RemoveRange(topic.TopicTags);
                topic.TopicTags.Clear();
                await ApplyTags(topic, req.Tags);
            }

            topic.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_UPDATED", actorId, $"Topic #{topic.Id} '{topic.Slug}' mis à jour.");

            return ServiceResult.Ok("Topic mis à jour.");
        }

        public async Task<ServiceResult> Delete(int actorId, string? actorRole, int topicId)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            Topic? topic = await _context.Topics
                .Where(ContentVisibility.Topics(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.NotFound("Topic introuvable.");

            if (!CanMutate(topic.AuthorId, actorId, actorRole))
                return ServiceResult.Fail("Action non autorisée.");

            // Hard-delete : récupère les corps des commentaires pour nettoyer les images
            // embarquées (topic + commentaires) une fois la suppression DB confirmée.
            List<(int AuthorId, string? Body)> embeddedBodies = (await _context.Comments
                    .Where(c => c.TopicId == topicId)
                    .Select(c => new { c.AuthorId, c.BodyMarkdown })
                    .ToListAsync())
                .Select(c => (c.AuthorId, (string?)c.BodyMarkdown))
                .Append((topic.AuthorId, topic.BodyMarkdown))
                .ToList();

            string slug = topic.Slug;
            _context.Topics.Remove(topic);
            await _context.SaveChangesAsync();

            await CleanupUploadedMediaAsync(embeddedBodies);

            string suffix = topic.AuthorId != actorId ? $" (auteur cible #{topic.AuthorId})" : string.Empty;
            await _auditLogger.LogAsync("TOPIC_DELETED", actorId, $"Topic #{topicId} '{slug}' supprimé.{suffix}");

            return ServiceResult.Ok("Topic supprimé.");
        }

        // --- Délégations (lecture, cycle de vie, traductions) ---

        public Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole) =>
            _queryService.GetBySlug(slug, currentUserId, currentRole);

        public Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId) =>
            _queryService.List(query, currentUserId);

        public Task IncrementView(string slug) =>
            _queryService.IncrementView(slug);

        public Task<ServiceResult> Publish(int actorId, int topicId) =>
            _controlService.Publish(actorId, topicId);

        public Task<ServiceResult> Pin(int topicId, bool pinned) =>
            _controlService.Pin(topicId, pinned);

        public Task<ServiceResult> Lock(int topicId, bool locked) =>
            _controlService.Lock(topicId, locked);

        public Task<ServiceResult> AcceptAnswer(int actorId, string? actorRole, int topicId, int commentId) =>
            _controlService.AcceptAnswer(actorId, actorRole, topicId, commentId);

        public Task<ServiceResult<BookmarkState>> ToggleBookmark(int actorId, string? actorRole, int topicId) =>
            _controlService.ToggleBookmark(actorId, actorRole, topicId);

        public Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int topicId, string targetSlug) =>
            _translationService.LinkTranslation(actorId, actorRole, topicId, targetSlug);

        // --- Helpers ---

        /// <summary>Auteur ou ADMIN+. Partagé avec <see cref="TopicTranslationService"/> (emplacement unique).</summary>
        internal static bool CanMutate(int authorId, int actorId, string? actorRole) =>
            authorId == actorId || Roles.Rank(actorRole) >= Roles.Rank(Roles.Admin);

        /// <summary>
        /// Supprime physiquement les images référencées dans les markdowns fournis, chacun limité
        /// aux médias de SON auteur (<c>uploads/users/{auteur}/…</c>) : citer l'URL publique du
        /// média d'un autre membre ne permet pas de l'effacer. Best-effort : exécuté après la
        /// suppression DB (hard-delete), les échecs ne doivent pas masquer le succès métier.
        /// </summary>
        private async Task CleanupUploadedMediaAsync(IEnumerable<(int AuthorId, string? Body)> bodies)
        {
            HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
            foreach ((int authorId, string? body) in bodies)
                paths.UnionWith(UploadReferenceScanner.ScanOwnedBy(authorId, body));

            // Supprime l'original ET ses dérivés WebP (feature 02) générés dans le même dossier.
            foreach (string path in paths)
                await _fileUploadService.DeleteWithDerivativesAsync(path);
        }

        /// <summary>Préférence de langue de l'auteur, repli sur Default si absente/invalide.</summary>
        private async Task<string> ResolveAuthorLanguage(int authorId)
        {
            string? pref = await _context.Users
                .Where(u => u.Id == authorId)
                .Select(u => u.PreferredLanguage)
                .FirstOrDefaultAsync();
            return SupportedLanguages.Canonical(pref) ?? SupportedLanguages.Default;
        }

        private async Task ApplyTags(Topic topic, IReadOnlyList<string>? tags)
        {
            if (tags == null || tags.Count == 0)
                return;

            HashSet<string> slugs = new();
            foreach (string raw in tags)
            {
                string slug = _slugService.Normalize(raw, TopicContentValidator.TagMaxLength);
                if (slug.Length < TopicContentValidator.TagMinLength || slug.Length > TopicContentValidator.TagMaxLength)
                    continue;
                slugs.Add(slug);
            }

            if (slugs.Count == 0)
                return;

            Dictionary<string, Tag> existing = await _context.Tags
                .Where(t => slugs.Contains(t.Slug))
                .ToDictionaryAsync(t => t.Slug);

            foreach (string slug in slugs)
            {
                if (!existing.TryGetValue(slug, out Tag? tag))
                {
                    tag = new Tag { Slug = slug, Name = slug };
                    _context.Tags.Add(tag);
                    existing[slug] = tag;
                }

                topic.TopicTags.Add(new TopicTag { Topic = topic, Tag = tag });
            }
        }
    }
}
