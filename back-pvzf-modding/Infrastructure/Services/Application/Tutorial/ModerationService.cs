using System.Linq.Expressions;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Tableau de bord MODDER+ : agrège brouillons et contenus récemment publiés (mini-cours + topics).
    /// Projections partagées (mêmes records de liste que les services Tutoriel/Forum) pour rester DRY.
    /// </summary>
    public class ModerationService : IModerationService
    {
        private const int RecentlyUpdatedDays = 30;

        private readonly AppDbContext _context;

        public ModerationService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<ModerationDashboard> GetDashboard(int actorId, string? actorRole)
        {
            bool isAdmin = Roles.Rank(actorRole) >= Roles.Rank(Roles.Admin);
            DateTime recentThreshold = DateTime.UtcNow.AddDays(-RecentlyUpdatedDays);

            // myDrafts : brouillons de l'appelant.
            ModerationBucket myDrafts = new(
                await _context.Lessons.AsNoTracking()
                    .Where(l => l.Status == ContentStatus.Draft && l.AuthorId == actorId)
                    .OrderByDescending(l => l.UpdatedAt ?? l.CreatedAt)
                    .Select(LessonToListItem).ToListAsync(),
                await _context.Topics.AsNoTracking()
                    .Where(t => t.Status == TopicStatus.Draft && t.AuthorId == actorId)
                    .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt)
                    .Select(TopicToListItem).ToListAsync());

            // needsReview : brouillons d'autres auteurs, exposés aux ADMIN+ seulement.
            ModerationBucket needsReview = isAdmin
                ? new(
                    await _context.Lessons.AsNoTracking()
                        .Where(l => l.Status == ContentStatus.Draft && l.AuthorId != actorId)
                        .OrderByDescending(l => l.UpdatedAt ?? l.CreatedAt)
                        .Select(LessonToListItem).ToListAsync(),
                    await _context.Topics.AsNoTracking()
                        .Where(t => t.Status == TopicStatus.Draft && t.AuthorId != actorId)
                        .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt)
                        .Select(TopicToListItem).ToListAsync())
                : new(Array.Empty<LessonListItem>(), Array.Empty<TopicListItem>());

            // recentlyUpdated : contenus publiés mis à jour dans la fenêtre récente.
            ModerationBucket recentlyUpdated = new(
                await _context.Lessons.AsNoTracking()
                    .Where(l => l.Status == ContentStatus.Published &&
                                l.UpdatedAt != null && l.UpdatedAt >= recentThreshold)
                    .OrderByDescending(l => l.UpdatedAt)
                    .Select(LessonToListItem).ToListAsync(),
                await _context.Topics.AsNoTracking()
                    .Where(t => t.Status == TopicStatus.Published &&
                                t.UpdatedAt != null && t.UpdatedAt >= recentThreshold)
                    .OrderByDescending(t => t.UpdatedAt)
                    .Select(TopicToListItem).ToListAsync());

            return new ModerationDashboard(myDrafts, needsReview, recentlyUpdated);
        }

        private static readonly Expression<Func<Lesson, LessonListItem>> LessonToListItem =
            l => new LessonListItem(
                l.Id, l.Slug, l.Title, l.Summary, l.Order, l.ReadingMinutes, l.Difficulty, l.Status);

        private static readonly Expression<Func<Topic, TopicListItem>> TopicToListItem =
            t => new TopicListItem(
                t.Id, t.Slug, t.Title, t.Type, t.Excerpt,
                new UserPreview(t.Author.Id, t.Author.Slug, t.Author.Username, t.Author.PdpPath, t.Author.Role, t.Author.SupporterSince),
                t.Category != null ? t.Category.Name : null,
                t.TopicTags.Select(tt => tt.Tag.Name).ToList(),
                t.Comments.Count, t.Reactions.Count, t.IsPinned, t.IsLocked,
                t.AcceptedAnswerId != null, t.CreatedAt, t.Language);
    }
}
