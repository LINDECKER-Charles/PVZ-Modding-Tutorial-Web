using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin
{
    /// <summary>
    /// Opérations de modération ADMIN sur le contenu : flux d'un utilisateur, soft-delete,
    /// file de modération des brouillons. Réutilise les projections de liste Forum/Tutoriel (DRY).
    /// </summary>
    public class AdminContentService : IAdminContentService
    {
        private const int ExcerptLength = 280;
        private const int DefaultPageSize = 20;
        private const int MaxPageSize = 100;

        private readonly AppDbContext _context;

        public AdminContentService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<PagedResult<AdminUserContentItem>> GetUserContent(int userId, int page, int pageSize)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);

            int offset = (page - 1) * pageSize;

            // Le flux admin fusionne deux entités hétérogènes (topics + commentaires). Un
            // Concat/UNION de deux projections vers le record positionnel n'est pas traduisible
            // de façon fiable par Npgsql : la set-operation porte des CASE/Substring conditionnels
            // et des positions nullables hétérogènes, ce qui jette InvalidOperationException à la
            // traduction (silencieux côté InMemory). On exécute donc chaque requête séparément,
            // triée + bornée côté SQL, puis on fusionne / trie / pagine en mémoire. Le volume par
            // utilisateur est borné, et borner chaque côté à (offset + pageSize) garantit que le
            // tri global « plus récent d'abord » reste correct à travers la pagination.
            int prefetch = offset + pageSize;

            // Excerpt borné côté SQL (Substring traduisible hors set-operation).
            List<AdminUserContentItem> topics = await _context.Topics
                .AsNoTracking()
                .Where(t => t.AuthorId == userId)
                .OrderByDescending(t => t.CreatedAt)
                .Take(prefetch)
                .Select(t => new AdminUserContentItem(
                    "topic",
                    t.Id,
                    t.Title,
                    t.Excerpt != null
                        ? t.Excerpt
                        : (t.BodyMarkdown.Length > ExcerptLength
                            ? t.BodyMarkdown.Substring(0, ExcerptLength)
                            : t.BodyMarkdown),
                    t.CreatedAt,
                    t.IsDeleted,
                    t.Slug))
                .ToListAsync();

            List<AdminUserContentItem> comments = await _context.Comments
                .AsNoTracking()
                .Where(c => c.AuthorId == userId)
                .OrderByDescending(c => c.CreatedAt)
                .Take(prefetch)
                .Select(c => new AdminUserContentItem(
                    "comment",
                    c.Id,
                    (string?)null,
                    c.BodyMarkdown.Length > ExcerptLength
                        ? c.BodyMarkdown.Substring(0, ExcerptLength)
                        : c.BodyMarkdown,
                    c.CreatedAt,
                    c.IsDeleted,
                    c.Topic.Slug))
                .ToListAsync();

            int topicsCount = await _context.Topics.CountAsync(t => t.AuthorId == userId);
            int commentsCount = await _context.Comments.CountAsync(c => c.AuthorId == userId);
            int total = topicsCount + commentsCount;

            // Fusion + tri global puis pagination en mémoire (les deux ensembles bornés à
            // prefetch contiennent à coup sûr la fenêtre [offset, offset+pageSize[).
            List<AdminUserContentItem> items = topics
                .Concat(comments)
                .OrderByDescending(i => i.CreatedAt)
                .Skip(offset)
                .Take(pageSize)
                .ToList();

            return new PagedResult<AdminUserContentItem>(items, total, pageSize, offset);
        }

        public async Task<bool> SoftDelete(AdminContentType type, int id)
        {
            switch (type)
            {
                case AdminContentType.Topic:
                {
                    Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == id);
                    if (topic == null)
                        return false;
                    if (!topic.IsDeleted)
                    {
                        topic.IsDeleted = true;
                        await _context.SaveChangesAsync();
                    }
                    return true;
                }
                case AdminContentType.Comment:
                {
                    Comment? comment = await _context.Comments.FirstOrDefaultAsync(c => c.Id == id);
                    if (comment == null)
                        return false;
                    if (!comment.IsDeleted)
                    {
                        comment.IsDeleted = true;
                        await _context.SaveChangesAsync();
                    }
                    return true;
                }
                default:
                    return false;
            }
        }

        public async Task<AdminModerationDashboard> GetModerationDashboard(int actorId)
        {
            // teamDrafts : tous les brouillons en attente (mini-cours + topics non supprimés).
            // On garde l'AuthorId joint au DTO en mémoire pour scinder needsReview sans
            // l'exposer dans les records de liste publics.
            List<DraftLesson> teamLessons = await _context.Lessons.AsNoTracking()
                .Where(l => l.Status == ContentStatus.Draft)
                .OrderByDescending(l => l.UpdatedAt ?? l.CreatedAt)
                .Select(l => new DraftLesson(
                    new LessonListItem(
                        l.Id, l.Slug, l.Title, l.Summary, l.Order, l.ReadingMinutes, l.Difficulty, l.Status,
                        l.Language),
                    l.AuthorId))
                .ToListAsync();

            List<DraftTopic> teamTopics = await _context.Topics.AsNoTracking()
                .Where(t => t.Status == TopicStatus.Draft && !t.IsDeleted)
                .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt)
                .Select(t => new DraftTopic(
                    new TopicListItem(
                        t.Id, t.Slug, t.Title, t.Type, t.Excerpt,
                        new UserPreview(t.Author.Id, t.Author.Slug, t.Author.Username, t.Author.PdpPath, t.Author.Role, t.Author.SupporterSince),
                        t.Category != null ? t.Category.Name : null,
                        t.TopicTags.Select(tt => tt.Tag.Name).ToList(),
                        t.Comments.Count, t.Reactions.Count, t.IsPinned, t.IsLocked,
                        t.AcceptedAnswerId != null, t.CreatedAt, t.Language, t.Score,
                        t.HiddenAt != null, t.HiddenReason, t.Status,
                        t.Category != null ? t.Category.Slug : null),
                    t.AuthorId))
                .ToListAsync();

            // needsReview : sous-ensemble rédigé par d'autres que l'admin appelant.
            ModerationBucket needsReview = new(
                teamLessons.Where(l => l.AuthorId != actorId).Select(l => l.Item).ToList(),
                teamTopics.Where(t => t.AuthorId != actorId).Select(t => t.Item).ToList());

            ModerationBucket teamDrafts = new(
                teamLessons.Select(l => l.Item).ToList(),
                teamTopics.Select(t => t.Item).ToList());

            return new AdminModerationDashboard(needsReview, teamDrafts);
        }

        private sealed record DraftLesson(LessonListItem Item, int AuthorId);
        private sealed record DraftTopic(TopicListItem Item, int AuthorId);
    }
}
