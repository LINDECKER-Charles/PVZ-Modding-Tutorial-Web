using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Search;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Search
{
    public class SearchService : ISearchService
    {
        private const int DefaultLimit = 20;
        private const int MaxLimit = 50;
        private const int MaxTags = 20;

        private static readonly IReadOnlyList<SearchLessonItem> NoLessons = Array.Empty<SearchLessonItem>();
        private static readonly IReadOnlyList<TopicListItem> NoTopics = Array.Empty<TopicListItem>();
        private static readonly IReadOnlyList<SearchTagItem> NoTags = Array.Empty<SearchTagItem>();

        private readonly AppDbContext _context;
        private readonly ITopicService _topicService;

        public SearchService(AppDbContext context, ITopicService topicService)
        {
            _context = context;
            _topicService = topicService;
        }

        public async Task<SearchResult> Search(string? q, SearchScope scope, string? language, int limit)
        {
            limit = Math.Clamp(limit <= 0 ? DefaultLimit : limit, 1, MaxLimit);
            string? term = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
            string? canonicalLanguage = SupportedLanguages.Canonical(language);

            bool wantTutorial = scope is SearchScope.All or SearchScope.Tutorial;
            bool wantForum = scope is SearchScope.All or SearchScope.Forum;

            IReadOnlyList<SearchLessonItem> lessons = wantTutorial
                ? await SearchLessons(term, canonicalLanguage, limit)
                : NoLessons;

            IReadOnlyList<TopicListItem> topics = wantForum
                ? await SearchTopics(term, canonicalLanguage, limit)
                : NoTopics;

            IReadOnlyList<SearchTagItem> tags = wantForum
                ? await PopularTags(term, canonicalLanguage)
                : NoTags;

            return new SearchResult(lessons, topics, tags);
        }

        private async Task<IReadOnlyList<SearchLessonItem>> SearchLessons(
            string? term, string? language, int limit)
        {
            if (term == null)
                return NoLessons;

            // Recherche = surface publique partagée : règle de visibilité d'un anonyme.
            IQueryable<Lesson> q = _context.Lessons
                .AsNoTracking()
                .Where(ContentVisibility.Lessons(ContentViewer.Anonymous));

            if (language != null)
                q = q.Where(l => l.Module.Language == language);

            string pattern = LikePattern.Contains(term);
            q = q.Where(l =>
                EF.Functions.ILike(l.Title, pattern) ||
                (l.Summary != null && EF.Functions.ILike(l.Summary, pattern)));

            return await q
                .OrderBy(l => l.Module.Order)
                .ThenBy(l => l.Order)
                .Take(limit)
                .Select(l => new SearchLessonItem(
                    l.Slug,
                    l.Title,
                    l.Module.Slug,
                    l.Module.Title,
                    l.Module.Language,
                    l.ReadingMinutes))
                .ToListAsync();
        }

        // Réutilise intégralement la projection/filtrage de TopicService.List (DRY) :
        // mêmes items que l'endpoint forum (Published, recherche ILIKE, langue).
        private async Task<IReadOnlyList<TopicListItem>> SearchTopics(
            string? term, string? language, int limit)
        {
            if (term == null)
                return NoTopics;

            TopicQuery query = new(
                Limit: limit,
                Offset: 0,
                Search: term,
                Status: TopicStatus.Published,
                Language: language,
                AllLanguages: language == null);

            PagedResult<TopicListItem> page = await _topicService.List(query, currentUserId: null);
            return page.Items;
        }

        // Agrégation tag -> nombre de topics publiés correspondants (filtre langue + q),
        // ou les tags les plus populaires globalement quand q est vide. Plafonné.
        private async Task<IReadOnlyList<SearchTagItem>> PopularTags(string? term, string? language)
        {
            IQueryable<Topic> publicTopics = _context.Topics
                .Where(ContentVisibility.Topics(ContentViewer.Anonymous));
            IQueryable<TopicTag> q = _context.TopicTags
                .AsNoTracking()
                .Where(tt => publicTopics.Any(t => t.Id == tt.TopicId));

            if (language != null)
                q = q.Where(tt => tt.Topic.Language == language);

            if (term != null)
            {
                string pattern = LikePattern.Contains(term);
                // Corps d'un sujet masqué : réservé au staff, jamais interrogeable ici (surface publique).
                q = q.Where(tt =>
                    EF.Functions.ILike(tt.Topic.Title, pattern) ||
                    (tt.Topic.HiddenAt == null && EF.Functions.ILike(tt.Topic.BodyMarkdown, pattern)) ||
                    EF.Functions.ILike(tt.Tag.Name, pattern));
            }

            // Ordonner/tronquer sur le grouping (type anonyme) puis matérialiser le DTO :
            // EF ne peut pas remapper OrderBy/ThenBy depuis les membres d'un record projeté.
            return await q
                .GroupBy(tt => tt.Tag.Name)
                .Select(g => new { Tag = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Tag)
                .Take(MaxTags)
                .Select(x => new SearchTagItem(x.Tag, x.Count))
                .ToListAsync();
        }
    }
}
