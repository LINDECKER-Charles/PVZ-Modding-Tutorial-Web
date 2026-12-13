using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class TopicQueryService : ITopicQueryService
    {
        /// <summary>Taille de page maximale de la liste du forum (endpoint anonyme).</summary>
        public const int MaxPageSize = 100;

        private readonly AppDbContext _context;
        private readonly ILanguageResolver _languageResolver;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ITopicTranslationService _translationService;

        public TopicQueryService(
            AppDbContext context,
            ILanguageResolver languageResolver,
            IHttpContextAccessor httpContextAccessor,
            ITopicTranslationService translationService)
        {
            _context = context;
            _languageResolver = languageResolver;
            _httpContextAccessor = httpContextAccessor;
            _translationService = translationService;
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

        public async Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            // AsSplitQuery : 3 collections (CodeSnippets, TopicTags, Reactions) en un seul
            // Include provoquent une explosion cartésienne (snippets × tags × réactions).
            // Brouillon / archivé : visible uniquement par l'auteur ou ADMIN+ (cf. ContentVisibility).
            Topic? topic = await _context.Topics
                .AsNoTracking()
                .AsSplitQuery()
                .Include(t => t.Author)
                .Include(t => t.Category)
                .Include(t => t.CodeSnippets)
                .Include(t => t.TopicTags).ThenInclude(tt => tt.Tag)
                .Include(t => t.Reactions)
                .Where(ContentVisibility.Topics(ContentViewer.Of(currentUserId, currentRole)))
                .FirstOrDefaultAsync(t => t.Slug == slug);

            if (topic == null)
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

            IReadOnlyList<TopicTranslationLink> translations =
                await _translationService.GetTopicTranslations(topic.TranslationGroupId, topic.Id);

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
                // Masqué : les extraits de code suivent le corps (staff seulement).
                isHidden && !isStaff
                    ? []
                    : topic.CodeSnippets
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
                isSaved,
                topic.Category?.Slug);
        }

        public async Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId)
        {
            // Les topics soft-deletés (modération) sont exclus de toute lecture publique.
            IQueryable<Topic> q = _context.Topics.AsNoTracking().Where(t => !t.IsDeleted);

            // « Mes sujets » : l'auteur authentifié liste ses propres sujets, brouillons/archivés
            // compris (visibles de lui par construction). Sinon (anonyme ou Mine=false) : vue
            // publique, règle de visibilité d'un anonyme quel que soit l'appelant.
            if (query.Mine && currentUserId.HasValue)
            {
                q = q.Where(t => t.AuthorId == currentUserId.Value);
                if (query.Status.HasValue)
                    q = q.Where(t => t.Status == query.Status.Value);
            }
            else
            {
                q = q.Where(ContentVisibility.Topics(ContentViewer.Anonymous));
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

            bool isStaff = CallerIsStaff();

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                string pattern = LikePattern.Contains(query.Search);
                // Le corps d'un sujet masqué n'est lisible que du staff : il ne doit pas non plus
                // servir d'oracle de recherche (préfixe par préfixe) aux autres.
                q = q.Where(t =>
                    EF.Functions.ILike(t.Title, pattern) ||
                    ((isStaff || t.HiddenAt == null) && EF.Functions.ILike(t.BodyMarkdown, pattern)));
            }

            int total = await q.CountAsync();

            int limit = query.Limit <= 0 ? 20 : Math.Min(query.Limit, MaxPageSize);
            int offset = query.Offset < 0 ? 0 : query.Offset;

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

        public async Task IncrementView(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return;

            await _context.Topics
                .Where(t => t.Slug == slug)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ViewCount, t => t.ViewCount + 1));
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
                t.HiddenReason,
                t.Status,
                t.Category != null ? t.Category.Slug : null);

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
                        t.HiddenReason,
                        t.Status,
                        t.Category != null ? t.Category.Slug : null),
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
