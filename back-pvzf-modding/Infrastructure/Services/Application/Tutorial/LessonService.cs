using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public class LessonService : ILessonService
    {
        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IAuditLogger _auditLogger;

        public LessonService(AppDbContext context, ISlugService slugService, IAuditLogger auditLogger)
        {
            _context = context;
            _slugService = slugService;
            _auditLogger = auditLogger;
        }

        public async Task<ServiceResult<string>> Create(int actorId, string? actorRole, int moduleId, CreateLessonRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<string>.Fail("Réservé aux modeurs.");

            if (!await _context.Modules.AnyAsync(m => m.Id == moduleId))
                return ServiceResult<string>.Fail("Module introuvable.");

            string title = (req.Title ?? string.Empty).Trim();
            string? validationError = ValidateLesson(title, req.Summary, req.BodyMarkdown,
                out string? summary, out string body);
            if (validationError != null)
                return ServiceResult<string>.Fail(validationError);

            string slug = await _slugService.GenerateUniqueLessonSlugAsync(title);

            int nextOrder = await _context.Lessons
                .Where(l => l.ModuleId == moduleId)
                .Select(l => (int?)l.Order)
                .MaxAsync() ?? -1;

            Lesson lesson = new()
            {
                ModuleId = moduleId,
                Slug = slug,
                Title = title,
                Summary = summary,
                BodyMarkdown = body,
                Order = nextOrder + 1,
                Status = req.Publish ? ContentStatus.Published : ContentStatus.Draft,
                ReadingMinutes = TutorialContent.EstimateReadingMinutes(body),
                AuthorId = actorId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Lessons.Add(lesson);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_CREATED", actorId, $"Lesson #{lesson.Id} '{slug}' créée.");
            if (lesson.Status == ContentStatus.Published)
                await _auditLogger.LogAsync("LESSON_PUBLISHED", actorId, $"Lesson #{lesson.Id} '{slug}' publiée.");

            return ServiceResult<string>.Ok("Mini-cours créé.", slug);
        }

        public async Task<ServiceResult> Update(int actorId, string? actorRole, int lessonId, UpdateLessonRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult.Fail("Réservé aux modeurs.");

            Lesson? lesson = await _context.Lessons.FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.Fail("Mini-cours introuvable.");

            string title = req.Title != null ? req.Title.Trim() : lesson.Title;
            string? rawSummary = req.Summary ?? lesson.Summary;
            string rawBody = req.BodyMarkdown ?? lesson.BodyMarkdown;

            string? validationError = ValidateLesson(title, rawSummary, rawBody,
                out string? summary, out string body);
            if (validationError != null)
                return ServiceResult.Fail(validationError);

            bool justPublished = req.Status == ContentStatus.Published
                                 && lesson.Status != ContentStatus.Published;

            lesson.Title = title;
            lesson.Summary = summary;
            if (req.BodyMarkdown != null)
            {
                lesson.BodyMarkdown = body;
                lesson.ReadingMinutes = TutorialContent.EstimateReadingMinutes(body);
            }
            if (req.Status.HasValue)
                lesson.Status = req.Status.Value;
            lesson.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_UPDATED", actorId, $"Lesson #{lesson.Id} '{lesson.Slug}' mise à jour.");
            if (justPublished)
                await _auditLogger.LogAsync("LESSON_PUBLISHED", actorId, $"Lesson #{lesson.Id} '{lesson.Slug}' publiée.");

            return ServiceResult.Ok("Mini-cours mis à jour.");
        }

        public async Task<ServiceResult> Delete(int actorId, string? actorRole, int lessonId)
        {
            if (!TutorialContent.CanDelete(actorRole))
                return ServiceResult.Fail("Suppression réservée aux administrateurs.");

            Lesson? lesson = await _context.Lessons.FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.Fail("Mini-cours introuvable.");

            string slug = lesson.Slug;
            _context.Lessons.Remove(lesson);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_DELETED", actorId, $"Lesson #{lessonId} '{slug}' supprimée.");

            return ServiceResult.Ok("Mini-cours supprimé.");
        }

        public async Task<ServiceResult> Reorder(int actorId, string? actorRole, int moduleId, ReorderRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult.Fail("Réservé aux modeurs.");

            if (req.OrderedIds == null || req.OrderedIds.Count == 0)
                return ServiceResult.Fail("Liste d'ordre vide.");

            List<Lesson> lessons = await _context.Lessons
                .Where(l => l.ModuleId == moduleId && req.OrderedIds.Contains(l.Id))
                .ToListAsync();

            if (lessons.Count != req.OrderedIds.Count)
                return ServiceResult.Fail("Un ou plusieurs mini-cours sont introuvables dans ce module.");

            Dictionary<int, Lesson> byId = lessons.ToDictionary(l => l.Id);
            for (int i = 0; i < req.OrderedIds.Count; i++)
                byId[req.OrderedIds[i]].Order = i;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_REORDERED", actorId,
                $"Réordonnancement de {lessons.Count} mini-cours du module #{moduleId}.");

            return ServiceResult.Ok("Mini-cours réordonnés.");
        }

        public async Task<LessonDetail?> GetBySlug(string slug, string? actorRole, bool includeDrafts)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            bool canSeeDrafts = includeDrafts && TutorialContent.CanContribute(actorRole);

            Lesson? lesson = await _context.Lessons
                .AsNoTracking()
                .Include(l => l.Author)
                .Include(l => l.Module)
                .FirstOrDefaultAsync(l => l.Slug == slug);

            if (lesson == null)
                return null;

            // Brouillon de mini-cours OU module non publié : invisible au public.
            if (!canSeeDrafts &&
                (lesson.Status != ContentStatus.Published || lesson.Module.Status != ContentStatus.Published))
                return null;

            // Navigation parmi les mini-cours visibles du même module, dans l'ordre.
            List<(int Order, string Slug, string Title)> siblings = await _context.Lessons
                .AsNoTracking()
                .Where(l => l.ModuleId == lesson.ModuleId &&
                            (canSeeDrafts || l.Status == ContentStatus.Published))
                .OrderBy(l => l.Order)
                .Select(l => new ValueTuple<int, string, string>(l.Order, l.Slug, l.Title))
                .ToListAsync();

            int index = siblings.FindIndex(s => s.Slug == lesson.Slug);
            LessonNav? previous = index > 0
                ? new LessonNav(siblings[index - 1].Slug, siblings[index - 1].Title)
                : null;
            LessonNav? next = index >= 0 && index < siblings.Count - 1
                ? new LessonNav(siblings[index + 1].Slug, siblings[index + 1].Title)
                : null;

            return new LessonDetail(
                lesson.Id, lesson.Slug, lesson.ModuleId, lesson.Module.Slug, lesson.Title, lesson.Summary,
                lesson.BodyMarkdown, lesson.Order, lesson.ReadingMinutes, lesson.Status,
                lesson.Module.Language, ToPreview(lesson.Author), lesson.CreatedAt, lesson.UpdatedAt,
                previous, next);
        }

        // --- Helpers ---

        private static string? ValidateLesson(
            string title, string? rawSummary, string? rawBody,
            out string? summary, out string body)
        {
            summary = string.IsNullOrWhiteSpace(rawSummary) ? null : rawSummary.Trim();
            body = (rawBody ?? string.Empty).Trim();

            if (title.Length < TutorialContent.TitleMinLength || title.Length > TutorialContent.LessonTitleMaxLength)
                return $"Le titre doit contenir entre {TutorialContent.TitleMinLength} et {TutorialContent.LessonTitleMaxLength} caractères.";

            if (summary != null && summary.Length > TutorialContent.LessonSummaryMaxLength)
                return $"Le résumé ne peut pas dépasser {TutorialContent.LessonSummaryMaxLength} caractères.";

            if (body.Length == 0)
                return "Le corps ne peut pas être vide.";

            if (body.Length > TutorialContent.BodyMaxLength)
                return $"Le corps ne peut pas dépasser {TutorialContent.BodyMaxLength} caractères.";

            return null;
        }

        private static UserPreview ToPreview(Domain.Entities.Users.User user) =>
            new(user.Id, user.Slug, user.Username, user.PdpPath, user.SupporterSince);
    }
}
