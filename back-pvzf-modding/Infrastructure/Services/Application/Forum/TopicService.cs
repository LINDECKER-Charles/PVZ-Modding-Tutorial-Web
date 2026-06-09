using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class TopicService : ITopicService
    {
        private const int TitleMinLength = 3;
        private const int TitleMaxLength = 200;
        private const int BodyMaxLength = 50_000;
        private const int ExcerptMaxLength = 280;
        private const int CodeMaxLength = 50_000;
        private const int MaxSnippets = 20;
        private const int MaxTags = 8;
        private const int TagMinLength = 2;
        private const int TagMaxLength = 40;

        private static readonly HashSet<string> AllowedLanguages = new(StringComparer.OrdinalIgnoreCase)
        {
            "csharp", "cpp", "lua", "python", "js", "ts",
            "json", "xml", "glsl", "hlsl", "bash", "plaintext"
        };

        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly INotificationService _notificationService;
        private readonly IAuditLogger _auditLogger;
        private readonly ILanguageResolver _languageResolver;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IFileUploadService _fileUploadService;

        public TopicService(
            AppDbContext context,
            ISlugService slugService,
            INotificationService notificationService,
            IAuditLogger auditLogger,
            ILanguageResolver languageResolver,
            IHttpContextAccessor httpContextAccessor,
            IFileUploadService fileUploadService)
        {
            _context = context;
            _slugService = slugService;
            _notificationService = notificationService;
            _auditLogger = auditLogger;
            _languageResolver = languageResolver;
            _httpContextAccessor = httpContextAccessor;
            _fileUploadService = fileUploadService;
        }

        /// <summary>
        /// Langue de l'appelant : claim <c>lang</c> si authentifié, sinon Accept-Language
        /// résolu, sinon repli. Sert de filtre par défaut sur la liste des topics.
        /// </summary>
        private string CallerLanguage()
        {
            HttpContext? ctx = _httpContextAccessor.HttpContext;
            string? langClaim = ctx?.User?.FindFirst(JwtService.LangClaim)?.Value;
            string acceptLanguage = ctx?.Request.Headers.AcceptLanguage.ToString() ?? string.Empty;
            return _languageResolver.Resolve(null, langClaim, acceptLanguage);
        }

        /// <summary>Rôle de l'appelant (claim), pour décider l'exposition du contenu masqué en liste.</summary>
        private bool CallerIsStaff()
        {
            string? role = _httpContextAccessor.HttpContext?.User is { } principal
                ? Roles.RoleOf(principal)
                : null;
            return Roles.Rank(role) >= Roles.Rank(Roles.Moddeur);
        }

        public async Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateTopicRequest req)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<string>.Fail("Action non autorisée.");

            if (req.Type == TopicType.Tutorial && Roles.Rank(actorRole) < Roles.Rank(Roles.Moddeur))
                return ServiceResult<string>.Fail("Seuls les modeurs peuvent publier des tutoriels.");

            string title = (req.Title ?? string.Empty).Trim();
            string? validationError = ValidateContent(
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
                topic.CodeSnippets = BuildSnippets(req.Snippets);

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

            Topic? topic = await _context.Topics
                .Include(t => t.CodeSnippets)
                .Include(t => t.TopicTags)
                .FirstOrDefaultAsync(t => t.Id == topicId);

            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            if (!CanMutate(topic.AuthorId, actorId, actorRole))
                return ServiceResult.Fail("Action non autorisée.");

            string title = req.Title != null ? req.Title.Trim() : topic.Title;
            string body = req.BodyMarkdown ?? topic.BodyMarkdown;
            string? excerpt = req.Excerpt ?? topic.Excerpt;

            string? validationError = ValidateContent(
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
                topic.CodeSnippets = BuildSnippets(req.Snippets);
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

            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            if (!CanMutate(topic.AuthorId, actorId, actorRole))
                return ServiceResult.Fail("Action non autorisée.");

            // Hard-delete : récupère les corps des commentaires pour nettoyer les images
            // embarquées (topic + commentaires) une fois la suppression DB confirmée.
            List<string> commentBodies = await _context.Comments
                .Where(c => c.TopicId == topicId)
                .Select(c => c.BodyMarkdown)
                .ToListAsync();

            string slug = topic.Slug;
            _context.Topics.Remove(topic);
            await _context.SaveChangesAsync();

            await CleanupUploadedMediaAsync(commentBodies.Append(topic.BodyMarkdown));

            string suffix = topic.AuthorId != actorId ? $" (auteur cible #{topic.AuthorId})" : string.Empty;
            await _auditLogger.LogAsync("TOPIC_DELETED", actorId, $"Topic #{topicId} '{slug}' supprimé.{suffix}");

            return ServiceResult.Ok("Topic supprimé.");
        }

        /// <summary>
        /// Supprime physiquement les images de forum (<c>uploads/forum-media/</c>) référencées
        /// dans les markdowns fournis. Best-effort : exécuté après la suppression DB (hard-delete),
        /// les échecs ne doivent pas masquer le succès métier.
        /// </summary>
        private async Task CleanupUploadedMediaAsync(IEnumerable<string?> markdownSources)
        {
            // Supprime l'original ET ses dérivés WebP (feature 02) générés dans le même dossier.
            foreach (string path in UploadReferenceScanner.Scan(markdownSources))
                await _fileUploadService.DeleteWithDerivativesAsync(path);
        }

        public async Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            // AsSplitQuery : 3 collections (CodeSnippets, TopicTags, Reactions) en un seul
            // Include provoquent une explosion cartésienne (snippets × tags × réactions).
            Topic? topic = await _context.Topics
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.Author)
                .Include(t => t.Category)
                .Include(t => t.CodeSnippets)
                .Include(t => t.TopicTags).ThenInclude(tt => tt.Tag)
                .Include(t => t.Reactions)
                .FirstOrDefaultAsync(t => t.Slug == slug);

            if (topic == null)
                return null;

            // Brouillon / archivé : visible uniquement par l'auteur ou un modérateur ADMIN+.
            bool canSeeUnpublished =
                currentUserId.HasValue &&
                (topic.AuthorId == currentUserId.Value ||
                 Roles.Rank(currentRole) >= Roles.Rank(Roles.Admin));

            if (topic.Status != TopicStatus.Published && !canSeeUnpublished)
                return null;

            // Topic soft-deleté : visible uniquement par un modérateur ADMIN+ (lecture de modération).
            bool isAdmin = Roles.Rank(currentRole) >= Roles.Rank(Roles.Admin);
            if (topic.IsDeleted && !isAdmin)
                return null;

            // Topic masqué (modération) : reste visible (≠ soft-delete) mais son corps n'est
            // exposé qu'au staff (MODDER+). Les non-staff voient IsHidden + le motif (transparence).
            bool isStaff = Roles.Rank(currentRole) >= Roles.Rank(Roles.Moddeur);
            bool isHidden = topic.HiddenAt != null;
            string body = isHidden && !isStaff ? string.Empty : topic.BodyMarkdown;

            IReadOnlyList<TopicTranslationLink> translations = await GetTopicTranslations(topic.TranslationGroupId, topic.Id);

            int? myVote = null;
            bool isSaved = false;
            if (currentUserId.HasValue)
            {
                myVote = await _context.Votes
                    .Where(v => v.TopicId == topic.Id && v.UserId == currentUserId.Value)
                    .Select(v => (int?)v.Value)
                    .FirstOrDefaultAsync();

                isSaved = await _context.TopicBookmarks
                    .AnyAsync(b => b.TopicId == topic.Id && b.UserId == currentUserId.Value);
            }

            return new TopicDetail(
                topic.Id,
                topic.Slug,
                topic.Title,
                topic.Type,
                topic.Status,
                body,
                ToPreview(topic.Author),
                topic.Category?.Name,
                topic.TopicTags.Select(tt => tt.Tag.Name).ToList(),
                topic.CodeSnippets
                    .OrderBy(s => s.Order)
                    .Select(s => new CodeSnippetDto(s.Id, s.Title, s.FileName, s.Language, s.Code, s.Order))
                    .ToList(),
                AggregateReactions(topic.Reactions, currentUserId),
                topic.ViewCount,
                topic.IsPinned,
                topic.IsLocked,
                topic.AcceptedAnswerId,
                topic.CreatedAt,
                topic.UpdatedAt,
                topic.Language,
                topic.TranslationGroupId,
                translations,
                topic.Score,
                myVote,
                isHidden,
                topic.HiddenReason,
                isSaved);
        }

        public async Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId)
        {
            // Les topics soft-deletés (modération) sont exclus de toute lecture publique.
            IQueryable<Topic> q = _context.Topics.AsNoTracking().Where(t => !t.IsDeleted);

            // « Mes sujets » : l'auteur authentifié peut lister ses brouillons/archivés.
            // Sinon (anonyme ou Mine=false), comportement public inchangé : Published only.
            if (query.Mine && currentUserId.HasValue)
            {
                q = q.Where(t => t.AuthorId == currentUserId.Value);
                if (query.Status.HasValue)
                    q = q.Where(t => t.Status == query.Status.Value);
            }
            else
            {
                q = q.Where(t => t.Status == TopicStatus.Published);
            }

            if (query.Type.HasValue)
                q = q.Where(t => t.Type == query.Type.Value);

            // Masque les questions résolues (réponse acceptée). Sans effet sur les
            // tutoriels, qui n'ont jamais de réponse acceptée.
            if (query.HideResolved)
                q = q.Where(t => t.AcceptedAnswerId == null);

            if (!string.IsNullOrWhiteSpace(query.Category))
                q = q.Where(t => t.Category != null && t.Category.Slug == query.Category);

            if (!string.IsNullOrWhiteSpace(query.Tag))
                q = q.Where(t => t.TopicTags.Any(tt => tt.Tag.Slug == query.Tag));

            if (!string.IsNullOrWhiteSpace(query.Author))
                q = q.Where(t => t.Author.Slug == query.Author);

            // Filtre par langue : AllLanguages=true le désactive. Sinon, langue explicite
            // (si supportée) ou, à défaut, langue de l'appelant (claim/Accept-Language).
            // Une langue explicite non supportée retombe sur la langue de l'appelant.
            if (!query.AllLanguages)
            {
                string filterLang = SupportedLanguages.Canonical(query.Language) ?? CallerLanguage();
                q = q.Where(t => t.Language == filterLang);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                string pattern = $"%{query.Search.Trim()}%";
                q = q.Where(t =>
                    EF.Functions.ILike(t.Title, pattern) ||
                    EF.Functions.ILike(t.BodyMarkdown, pattern));
            }

            int total = await q.CountAsync();

            int limit = query.Limit <= 0 ? 20 : query.Limit;
            int offset = query.Offset < 0 ? 0 : query.Offset;

            bool isStaff = CallerIsStaff();

            if (query.Sort == TopicSort.Hot)
                return await ListHot(q, total, limit, offset, isStaff);

            // « Aucune réponse » : restreint aux topics sans commentaire actif (non
            // supprimé) avant pagination, d'où un recalcul du total post-filtre.
            if (query.Sort == TopicSort.Unanswered)
            {
                q = q.Where(t => !t.Comments.Any(c => !c.IsDeleted));
                total = await q.CountAsync();
            }

            IOrderedQueryable<Topic> ordered = q.OrderByDescending(t => t.IsPinned);
            q = query.Sort switch
            {
                TopicSort.Popular => ordered.ThenByDescending(t => t.Reactions.Count),
                TopicSort.MostCommented => ordered.ThenByDescending(t => t.Comments.Count),
                TopicSort.Top => ordered.ThenByDescending(t => t.Score).ThenByDescending(t => t.LastActivityAt),
                _ => ordered.ThenByDescending(t => t.LastActivityAt)
            };

            List<TopicListItem> items = await q
                .Skip(offset)
                .Take(limit)
                .Select(ListItemProjection(isStaff))
                .ToListAsync();

            return new PagedResult<TopicListItem>(items, total, limit, offset);
        }

        public async Task<ServiceResult> Publish(int actorId, int topicId)
        {
            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            if (topic.AuthorId != actorId)
                return ServiceResult.Fail("Action non autorisée.");

            if (topic.Status == TopicStatus.Published)
                return ServiceResult.Fail("Topic déjà publié.");

            topic.Status = TopicStatus.Published;
            topic.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_PUBLISHED", actorId, $"Topic #{topic.Id} '{topic.Slug}' publié.");

            return ServiceResult.Ok("Topic publié.");
        }

        public async Task<ServiceResult> Pin(int topicId, bool pinned)
        {
            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            topic.IsPinned = pinned;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_PINNED", null,
                $"Topic #{topic.Id} '{topic.Slug}' {(pinned ? "épinglé" : "désépinglé")}.");

            return ServiceResult.Ok(pinned ? "Topic épinglé." : "Topic désépinglé.");
        }

        public async Task<ServiceResult> Lock(int topicId, bool locked)
        {
            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            topic.IsLocked = locked;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_LOCKED", null,
                $"Topic #{topic.Id} '{topic.Slug}' {(locked ? "verrouillé" : "déverrouillé")}.");

            return ServiceResult.Ok(locked ? "Topic verrouillé." : "Topic déverrouillé.");
        }

        public async Task<ServiceResult> AcceptAnswer(int actorId, string? actorRole, int topicId, int commentId)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            Comment? comment = await _context.Comments.FirstOrDefaultAsync(c => c.Id == commentId);
            if (comment == null)
                return ServiceResult.Fail("Commentaire introuvable.");

            if (comment.TopicId != topicId)
                return ServiceResult.Fail("Le commentaire n'appartient pas à ce topic.");

            bool isOwner = topic.AuthorId == actorId;
            if (!isOwner && Roles.Rank(actorRole) < Roles.Rank(Roles.Moddeur))
                return ServiceResult.Fail("Action non autorisée.");

            topic.AcceptedAnswerId = commentId;
            topic.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            if (comment.AuthorId != actorId)
                await _notificationService.CreateAsync(
                    comment.AuthorId,
                    "answer_accepted",
                    "Votre réponse a été acceptée",
                    $"/topics/{topic.Slug}#c{comment.Id}");

            await _auditLogger.LogAsync("ANSWER_ACCEPTED", actorId,
                $"Commentaire #{commentId} accepté comme solution du topic #{topicId} '{topic.Slug}'.");

            return ServiceResult.Ok("Réponse acceptée.");
        }

        public async Task IncrementView(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return;

            await _context.Topics
                .Where(t => t.Slug == slug)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ViewCount, t => t.ViewCount + 1));
        }

        public async Task<ServiceResult<BookmarkState>> ToggleBookmark(int actorId, string? actorRole, int topicId)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<BookmarkState>.Fail("Action non autorisée.");

            // Le sujet doit exister et être lisible publiquement (pas de favori sur un contenu retiré).
            bool topicExists = await _context.Topics
                .AnyAsync(t => t.Id == topicId && !t.IsDeleted && t.Status == TopicStatus.Published);
            if (!topicExists)
                return ServiceResult<BookmarkState>.Fail("Topic introuvable.");

            TopicBookmark? existing = await _context.TopicBookmarks
                .FirstOrDefaultAsync(b => b.TopicId == topicId && b.UserId == actorId);

            bool isSaved;
            if (existing != null)
            {
                _context.TopicBookmarks.Remove(existing);
                isSaved = false;
            }
            else
            {
                _context.TopicBookmarks.Add(new TopicBookmark
                {
                    UserId = actorId,
                    TopicId = topicId,
                    CreatedAt = DateTime.UtcNow
                });
                isSaved = true;
            }

            await _context.SaveChangesAsync();

            return ServiceResult<BookmarkState>.Ok(
                isSaved ? "Sujet enregistré." : "Sujet retiré.",
                new BookmarkState(isSaved));
        }

        public async Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int topicId, string targetSlug)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            if (!CanMutate(topic.AuthorId, actorId, actorRole) &&
                Roles.Rank(actorRole) < Roles.Rank(Roles.Moddeur))
                return ServiceResult.Fail("Action non autorisée.");

            string? slug = targetSlug?.Trim();
            if (string.IsNullOrEmpty(slug))
                return ServiceResult.Fail("Slug cible requis.");

            Topic? target = await _context.Topics.FirstOrDefaultAsync(t => t.Slug == slug);
            if (target == null)
                return ServiceResult.Fail("Topic cible introuvable.");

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

        /// <summary>
        /// Autres topics PUBLIÉS partageant le même groupe de traduction non-null, soi-même exclu.
        /// Groupe null -> liste vide.
        /// </summary>
        private async Task<IReadOnlyList<TopicTranslationLink>> GetTopicTranslations(Guid? groupId, int selfId)
        {
            if (groupId is not { } group)
                return Array.Empty<TopicTranslationLink>();

            return await _context.Topics
                .AsNoTracking()
                .Where(t => t.TranslationGroupId == group && t.Id != selfId &&
                            t.Status == TopicStatus.Published)
                .Select(t => new TopicTranslationLink(t.Language, t.Slug, t.Title))
                .ToListAsync();
        }

        // --- Helpers ---

        // Projection partagée Topic -> TopicListItem (traduisible côté base). Le résumé d'un
        // topic masqué n'est exposé qu'au staff ; les non-staff voient IsHidden + le motif.
        private static System.Linq.Expressions.Expression<Func<Topic, TopicListItem>> ListItemProjection(bool isStaff) =>
            t => new TopicListItem(
                t.Id,
                t.Slug,
                t.Title,
                t.Type,
                t.HiddenAt != null && !isStaff ? null : t.Excerpt,
                new UserPreview(t.Author.Id, t.Author.Slug, t.Author.Username, t.Author.PdpPath, t.Author.Role, t.Author.SupporterSince),
                t.Category != null ? t.Category.Name : null,
                t.TopicTags.Select(tt => tt.Tag.Name).ToList(),
                t.Comments.Count,
                t.Reactions.Count,
                t.IsPinned,
                t.IsLocked,
                t.AcceptedAnswerId != null,
                t.CreatedAt,
                t.Language,
                t.Score,
                t.HiddenAt != null,
                t.HiddenReason);

        // Tri « Hot » : score amorti (reactions*2 + comments*3) / (heures_depuis_activité + 2)^1.5,
        // épinglés toujours en tête. Le score (power, diff de dates) n'est pas fiablement traduisible
        // en LINQ-to-SQL tous fournisseurs confondus ; on borne donc l'ensemble candidat côté base
        // (top-N par activité récente, fenêtre = offset+limit plafonnée), puis on score et pagine en
        // mémoire. La pagination « Hot » étant bornée, la fenêtre couvre largement les pages servies.
        private const int HotCandidateCap = 500;

        private async Task<PagedResult<TopicListItem>> ListHot(
            IQueryable<Topic> q, int total, int limit, int offset, bool isStaff)
        {
            int window = Math.Min(offset + limit, HotCandidateCap);

            var candidates = await q
                .OrderByDescending(t => t.IsPinned)
                .ThenByDescending(t => t.LastActivityAt)
                .Take(window)
                .Select(t => new HotCandidate(
                    new TopicListItem(
                        t.Id,
                        t.Slug,
                        t.Title,
                        t.Type,
                        t.HiddenAt != null && !isStaff ? null : t.Excerpt,
                        new UserPreview(t.Author.Id, t.Author.Slug, t.Author.Username, t.Author.PdpPath, t.Author.Role, t.Author.SupporterSince),
                        t.Category != null ? t.Category.Name : null,
                        t.TopicTags.Select(tt => tt.Tag.Name).ToList(),
                        t.Comments.Count,
                        t.Reactions.Count,
                        t.IsPinned,
                        t.IsLocked,
                        t.AcceptedAnswerId != null,
                        t.CreatedAt,
                        t.Language,
                        t.Score,
                        t.HiddenAt != null,
                        t.HiddenReason),
                    t.IsPinned,
                    t.LastActivityAt,
                    t.Reactions.Count,
                    t.Comments.Count))
                .ToListAsync();

            DateTime now = DateTime.UtcNow;

            List<TopicListItem> items = candidates
                .OrderByDescending(c => c.IsPinned)
                .ThenByDescending(c => HotScore(c.ReactionCount, c.CommentCount, c.LastActivityAt, now))
                .Skip(offset)
                .Take(limit)
                .Select(c => c.Item)
                .ToList();

            return new PagedResult<TopicListItem>(items, total, limit, offset);
        }

        private sealed record HotCandidate(
            TopicListItem Item, bool IsPinned, DateTime LastActivityAt, int ReactionCount, int CommentCount);

        private static double HotScore(int reactionCount, int commentCount, DateTime lastActivityAt, DateTime now)
        {
            double hours = Math.Max(0d, (now - lastActivityAt).TotalHours);
            return (reactionCount * 2 + commentCount * 3) / Math.Pow(hours + 2, 1.5);
        }

        private static bool CanMutate(int authorId, int actorId, string? actorRole) =>
            authorId == actorId || Roles.Rank(actorRole) >= Roles.Rank(Roles.Admin);

        /// <summary>Préférence de langue de l'auteur, repli sur Default si absente/invalide.</summary>
        private async Task<string> ResolveAuthorLanguage(int authorId)
        {
            string? pref = await _context.Users
                .Where(u => u.Id == authorId)
                .Select(u => u.PreferredLanguage)
                .FirstOrDefaultAsync();
            return SupportedLanguages.Canonical(pref) ?? SupportedLanguages.Default;
        }

        private static string? ValidateContent(
            string title,
            string? rawBody,
            string? rawExcerpt,
            IReadOnlyList<CodeSnippetInput>? snippets,
            IReadOnlyList<string>? tags,
            out string body,
            out string? excerpt)
        {
            body = (rawBody ?? string.Empty).Trim();
            excerpt = string.IsNullOrWhiteSpace(rawExcerpt) ? null : rawExcerpt.Trim();

            if (title.Length < TitleMinLength || title.Length > TitleMaxLength)
                return $"Le titre doit contenir entre {TitleMinLength} et {TitleMaxLength} caractères.";

            if (body.Length == 0)
                return "Le corps ne peut pas être vide.";

            if (body.Length > BodyMaxLength)
                return $"Le corps ne peut pas dépasser {BodyMaxLength} caractères.";

            if (excerpt != null && excerpt.Length > ExcerptMaxLength)
                return $"Le résumé ne peut pas dépasser {ExcerptMaxLength} caractères.";

            if (snippets != null)
            {
                if (snippets.Count > MaxSnippets)
                    return $"Un topic ne peut pas contenir plus de {MaxSnippets} extraits de code.";

                foreach (CodeSnippetInput snippet in snippets)
                {
                    string code = (snippet.Code ?? string.Empty).Trim();
                    if (code.Length == 0)
                        return "Un extrait de code ne peut pas être vide.";

                    if (code.Length > CodeMaxLength)
                        return $"Un extrait de code ne peut pas dépasser {CodeMaxLength} caractères.";

                    if (string.IsNullOrWhiteSpace(snippet.Language) ||
                        !AllowedLanguages.Contains(snippet.Language.Trim()))
                        return $"Langage non supporté : '{snippet.Language}'.";
                }
            }

            if (tags != null && tags.Count > MaxTags)
                return $"Un topic ne peut pas avoir plus de {MaxTags} tags.";

            return null;
        }

        private List<CodeSnippet> BuildSnippets(IReadOnlyList<CodeSnippetInput> inputs) =>
            inputs.Select(s => new CodeSnippet
            {
                Title = s.Title,
                FileName = s.FileName,
                Language = s.Language.Trim().ToLowerInvariant(),
                Code = s.Code.Trim(),
                Order = s.Order
            }).ToList();

        private async Task ApplyTags(Topic topic, IReadOnlyList<string>? tags)
        {
            if (tags == null || tags.Count == 0)
                return;

            HashSet<string> slugs = new();
            foreach (string raw in tags)
            {
                string slug = _slugService.Normalize(raw, TagMaxLength);
                if (slug.Length < TagMinLength || slug.Length > TagMaxLength)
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

        private static IReadOnlyList<ReactionSummary> AggregateReactions(
            IEnumerable<Reaction> reactions, int? currentUserId) =>
            reactions
                .GroupBy(r => r.Type)
                .Select(g => new ReactionSummary(
                    g.Key,
                    g.Count(),
                    currentUserId.HasValue && g.Any(r => r.UserId == currentUserId.Value)))
                .ToList();

        private static UserPreview ToPreview(Domain.Entities.Users.User user) =>
            new(user.Id, user.Slug, user.Username, user.PdpPath, user.Role, user.SupporterSince);
    }
}
