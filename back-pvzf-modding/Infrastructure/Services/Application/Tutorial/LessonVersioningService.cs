using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public class LessonVersioningService : ILessonVersioningService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogger _auditLogger;

        public LessonVersioningService(AppDbContext context, IAuditLogger auditLogger)
        {
            _context = context;
            _auditLogger = auditLogger;
        }

        public async Task<ServiceResult<IReadOnlyList<LessonVersionListItem>>> GetVersions(ContentViewer viewer, int lessonId)
        {
            if (!TutorialContent.CanContribute(viewer.Role))
                return ServiceResult<IReadOnlyList<LessonVersionListItem>>.Fail("Réservé aux modeurs.");

            if (!await IsVisible(viewer, lessonId))
                return ServiceResult<IReadOnlyList<LessonVersionListItem>>.NotFound("Mini-cours introuvable.");

            List<LessonVersionListItem> versions = await _context.LessonVersions
                .AsNoTracking()
                .Where(v => v.LessonId == lessonId)
                .OrderByDescending(v => v.VersionNumber)
                .Select(v => new LessonVersionListItem(
                    v.VersionNumber,
                    new UserPreview(v.Editor.Id, v.Editor.Slug, v.Editor.Username, v.Editor.PdpPath, v.Editor.Role, v.Editor.SupporterSince),
                    v.CreatedAt))
                .ToListAsync();

            return ServiceResult<IReadOnlyList<LessonVersionListItem>>.Ok("Versions récupérées.", versions);
        }

        public async Task<ServiceResult<LessonVersionDetail>> GetVersion(ContentViewer viewer, int lessonId, int versionNumber)
        {
            if (!TutorialContent.CanContribute(viewer.Role))
                return ServiceResult<LessonVersionDetail>.Fail("Réservé aux modeurs.");

            if (!await IsVisible(viewer, lessonId))
                return ServiceResult<LessonVersionDetail>.NotFound("Mini-cours introuvable.");

            LessonVersion? version = await _context.LessonVersions
                .AsNoTracking()
                .Include(v => v.Editor)
                .FirstOrDefaultAsync(v => v.LessonId == lessonId && v.VersionNumber == versionNumber);
            if (version == null)
                return ServiceResult<LessonVersionDetail>.Fail("Version introuvable.");

            LessonVersionDetail detail = new(
                version.VersionNumber, version.Title, version.Summary, version.Difficulty,
                LessonContentSerializer.DeserializeBlocks(version.BlocksJson),
                version.CreatedAt, ToPreview(version.Editor));

            return ServiceResult<LessonVersionDetail>.Ok("Version récupérée.", detail);
        }

        public async Task<ServiceResult> RestoreVersion(int actorId, string? actorRole, int lessonId, int versionNumber)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult.Fail("Réservé aux modeurs.");

            Lesson? lesson = await _context.Lessons
                .Include(l => l.ContentBlocks)
                .Where(ContentVisibility.Lessons(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.NotFound("Mini-cours introuvable.");

            LessonVersion? version = await _context.LessonVersions
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.LessonId == lessonId && v.VersionNumber == versionNumber);
            if (version == null)
                return ServiceResult.Fail("Version introuvable.");

            // Snapshot de l'état courant avant restauration, puis application de l'état de la version.
            await SnapshotLesson(lesson, actorId);

            lesson.Title = version.Title;
            lesson.Summary = version.Summary;
            lesson.Difficulty = version.Difficulty;

            IReadOnlyList<ContentBlockDto> snapshotBlocks = LessonContentSerializer.DeserializeBlocks(version.BlocksJson);
            List<ContentBlock> restored = snapshotBlocks
                .OrderBy(b => b.Order)
                .Select((b, idx) => LessonBlockBuilder.FromBlockDto(b, idx))
                .ToList();

            _context.ContentBlocks.RemoveRange(lesson.ContentBlocks);
            lesson.ContentBlocks = restored;
            string bodyText = LessonBlockBuilder.BodyTextFromBlocks(restored);
            lesson.BodyMarkdown = bodyText;
            lesson.ReadingMinutes = TutorialContent.EstimateReadingMinutes(bodyText);
            lesson.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_VERSION_RESTORED", actorId,
                $"Mini-cours #{lesson.Id} '{lesson.Slug}' restauré à la version #{versionNumber}.");

            return ServiceResult.Ok("Version restaurée.");
        }

        private Task<bool> IsVisible(ContentViewer viewer, int lessonId) =>
            _context.Lessons
                .Where(ContentVisibility.Lessons(viewer))
                .AnyAsync(l => l.Id == lessonId);

        public async Task SnapshotLesson(Lesson lesson, int editorId)
        {
            int lastVersion = await _context.LessonVersions
                .Where(v => v.LessonId == lesson.Id)
                .Select(v => (int?)v.VersionNumber)
                .MaxAsync() ?? 0;

            List<ContentBlockDto> blocks = lesson.ContentBlocks
                .OrderBy(b => b.Order)
                .Select(LessonBlockBuilder.ToBlockDto)
                .ToList();

            _context.LessonVersions.Add(new LessonVersion
            {
                LessonId = lesson.Id,
                VersionNumber = lastVersion + 1,
                Title = lesson.Title,
                Summary = lesson.Summary,
                Difficulty = lesson.Difficulty,
                BlocksJson = LessonContentSerializer.SerializeBlocks(blocks),
                EditorId = editorId,
                CreatedAt = DateTime.UtcNow
            });
        }

        private static UserPreview ToPreview(Domain.Entities.Users.User user) =>
            new(user.Id, user.Slug, user.Username, user.PdpPath, user.Role, user.SupporterSince);
    }
}
