using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Façade publique des mini-cours : CRUD + lecture + discussion. La validation/projection
    /// des blocs est déléguée à <see cref="LessonBlockBuilder"/> et l'historique de versions
    /// à <see cref="ILessonVersioningService"/> (contrat <see cref="ILessonService"/> inchangé).
    /// </summary>
    public class LessonService : ILessonService
    {
        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IAuditLogger _auditLogger;
        private readonly ITopicService _topicService;
        private readonly IFileUploadService _fileUploadService;
        private readonly ILessonVersioningService _versioningService;

        public LessonService(AppDbContext context, ISlugService slugService, IAuditLogger auditLogger, ITopicService topicService, IFileUploadService fileUploadService, ILessonVersioningService versioningService)
        {
            _context = context;
            _slugService = slugService;
            _auditLogger = auditLogger;
            _topicService = topicService;
            _fileUploadService = fileUploadService;
            _versioningService = versioningService;
        }

        public async Task<ServiceResult<string>> Create(int actorId, string? actorRole, int moduleId, CreateLessonRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<string>.Fail("Réservé aux modeurs.");

            // Un module = une langue : la langue de la leçon est TOUJOURS celle du module porteur.
            // Module brouillon d'un tiers : introuvable (cf. ContentVisibility).
            string? moduleLanguage = await _context.Modules
                .Where(ContentVisibility.Modules(ContentViewer.Of(actorId, actorRole)))
                .Where(m => m.Id == moduleId)
                .Select(m => m.Language)
                .FirstOrDefaultAsync();
            if (moduleLanguage == null)
                return ServiceResult<string>.NotFound("Module introuvable.");

            string language = SupportedLanguages.Canonical(moduleLanguage) ?? SupportedLanguages.Default;

            string title = (req.Title ?? string.Empty).Trim();
            string? metaError = LessonBlockBuilder.ValidateLessonMeta(title, req.Summary, out string? summary);
            if (metaError != null)
                return ServiceResult<string>.Fail(metaError);

            string? difficultyError = LessonBlockBuilder.ValidateDifficulty(req.Difficulty);
            if (difficultyError != null)
                return ServiceResult<string>.Fail(difficultyError);

            string? blocksError = LessonBlockBuilder.BuildBlocks(req.Blocks, req.BodyMarkdown,
                out List<ContentBlock> blocks, out string bodyText);
            if (blocksError != null)
                return ServiceResult<string>.Fail(blocksError);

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
                Language = language,
                BodyMarkdown = bodyText,
                Order = nextOrder + 1,
                Status = req.Publish ? ContentStatus.Published : ContentStatus.Draft,
                ReadingMinutes = TutorialContent.EstimateReadingMinutes(bodyText),
                Difficulty = req.Difficulty,
                AuthorId = actorId,
                CreatedAt = DateTime.UtcNow,
                ContentBlocks = blocks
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

            // Brouillon d'un tiers (ou mini-cours d'un module brouillon d'un tiers) : introuvable.
            Lesson? lesson = await _context.Lessons
                .Include(l => l.ContentBlocks)
                .Where(ContentVisibility.Lessons(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.NotFound("Mini-cours introuvable.");

            string title = req.Title != null ? req.Title.Trim() : lesson.Title;
            string? rawSummary = req.Summary ?? lesson.Summary;

            string? metaError = LessonBlockBuilder.ValidateLessonMeta(title, rawSummary, out string? summary);
            if (metaError != null)
                return ServiceResult.Fail(metaError);

            string? difficultyError = LessonBlockBuilder.ValidateDifficulty(req.Difficulty);
            if (difficultyError != null)
                return ServiceResult.Fail(difficultyError);

            // Reconstruction des blocs uniquement si la requête en fournit (rebuild atomique).
            bool rebuildBlocks = req.Blocks != null || req.BodyMarkdown != null;
            List<ContentBlock>? newBlocks = null;
            string? newBodyText = null;
            if (rebuildBlocks)
            {
                string? blocksError = LessonBlockBuilder.BuildBlocks(req.Blocks, req.BodyMarkdown,
                    out newBlocks, out newBodyText);
                if (blocksError != null)
                    return ServiceResult.Fail(blocksError);
            }

            bool justPublished = req.Status == ContentStatus.Published
                                 && lesson.Status != ContentStatus.Published;

            // Snapshot de l'état COURANT avant application du nouvel état (historique des versions).
            // Pas de SaveChanges dans le snapshot : commit atomique avec la mise à jour ci-dessous.
            await _versioningService.SnapshotLesson(lesson, actorId);

            // Un module = une langue : re-synchronise la langue de la leçon sur celle du module porteur.
            string? moduleLanguage = await _context.Modules
                .Where(m => m.Id == lesson.ModuleId)
                .Select(m => m.Language)
                .FirstOrDefaultAsync();
            if (moduleLanguage != null)
                lesson.Language = moduleLanguage;

            lesson.Title = title;
            lesson.Summary = summary;
            if (req.Difficulty.HasValue)
                lesson.Difficulty = req.Difficulty;
            if (rebuildBlocks)
            {
                // Supprime les blocs existants puis insère la nouvelle liste ordonnée.
                _context.ContentBlocks.RemoveRange(lesson.ContentBlocks);
                lesson.ContentBlocks = newBlocks!;
                lesson.BodyMarkdown = newBodyText!;
                lesson.ReadingMinutes = TutorialContent.EstimateReadingMinutes(newBodyText!);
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

            Lesson? lesson = await _context.Lessons
                .Include(l => l.ContentBlocks)
                .Where(ContentVisibility.Lessons(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.NotFound("Mini-cours introuvable.");

            // Hard-delete : collecte les médias uploadés (lesson-media) embarqués dans les blocs
            // avant suppression, pour les libérer une fois la suppression DB confirmée. Les URLs
            // de blocs vidéo sont des embeds externes ; le scanner ne retient que uploads/...
            List<string?> blockMediaSources = lesson.ContentBlocks
                .SelectMany(b => new[] { b.ImagesJson, b.CompareBeforeUrl, b.CompareAfterUrl, b.VideoUrl })
                .ToList();

            string slug = lesson.Slug;
            _context.Lessons.Remove(lesson);
            await _context.SaveChangesAsync();

            // Supprime l'original ET ses dérivés WebP (feature 02) générés dans le même dossier.
            foreach (string path in UploadReferenceScanner.Scan(blockMediaSources))
                await _fileUploadService.DeleteWithDerivativesAsync(path);

            await _auditLogger.LogAsync("LESSON_DELETED", actorId, $"Lesson #{lessonId} '{slug}' supprimée.");

            return ServiceResult.Ok("Mini-cours supprimé.");
        }

        public async Task<ServiceResult> Reorder(int actorId, string? actorRole, int moduleId, ReorderRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult.Fail("Réservé aux modeurs.");

            if (req.OrderedIds == null || req.OrderedIds.Count == 0)
                return ServiceResult.Fail("Liste d'ordre vide.");

            // Seuls les mini-cours visibles de l'appelant sont réordonnables (cf. ContentVisibility).
            List<Lesson> lessons = await _context.Lessons
                .Where(ContentVisibility.Lessons(ContentViewer.Of(actorId, actorRole)))
                .Where(l => l.ModuleId == moduleId && req.OrderedIds.Contains(l.Id))
                .ToListAsync();

            if (lessons.Count != req.OrderedIds.Count)
                return ServiceResult.NotFound("Un ou plusieurs mini-cours sont introuvables dans ce module.");

            Dictionary<int, Lesson> byId = lessons.ToDictionary(l => l.Id);
            for (int i = 0; i < req.OrderedIds.Count; i++)
                byId[req.OrderedIds[i]].Order = i;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_REORDERED", actorId,
                $"Réordonnancement de {lessons.Count} mini-cours du module #{moduleId}.");

            return ServiceResult.Ok("Mini-cours réordonnés.");
        }

        public async Task<ServiceResult<string>> CreateDiscussion(int actorId, string? actorRole, int lessonId)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<string>.Fail("Action non autorisée.");

            Lesson? lesson = await _context.Lessons
                .Include(l => l.Module)
                .Where(ContentVisibility.Lessons(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult<string>.NotFound("Mini-cours introuvable.");

            // La discussion est un topic PUBLIÉ qui cite le titre et le lien du mini-cours : elle ne
            // s'ouvre que sur un contenu déjà public, sans quoi elle divulguerait le brouillon.
            bool isPublic = await _context.Lessons
                .Where(ContentVisibility.Lessons(ContentViewer.Anonymous))
                .AnyAsync(l => l.Id == lessonId);
            if (!isPublic)
                return ServiceResult<string>.Fail("La discussion s'ouvre une fois le mini-cours publié.");

            // Topic déjà rattaché : on renvoie son slug (idempotent).
            if (lesson.DiscussionTopicId is { } existingId)
            {
                string? existingSlug = await _context.Topics
                    .Where(t => t.Id == existingId)
                    .Select(t => t.Slug)
                    .FirstOrDefaultAsync();
                if (existingSlug != null)
                    return ServiceResult<string>.Ok("Discussion existante.", existingSlug);
            }

            string body =
                $"Espace de discussion du mini-cours [**{lesson.Title}**](/tutorial/lessons/{lesson.Slug}).\n\n" +
                "Posez vos questions et partagez vos retours ici.";

            CreateTopicRequest topicReq = new(
                Title: $"Discussion — {lesson.Title}",
                Type: TopicType.Question,
                BodyMarkdown: body,
                Excerpt: null,
                CategoryId: null,
                Tags: null,
                Snippets: null,
                Publish: true,
                Language: lesson.Language);

            ServiceResult<string> created = await _topicService.Create(actorId, actorRole, topicReq);
            if (!created.Success || created.Data == null)
                return ServiceResult<string>.Fail(created.Message);

            int topicId = await _context.Topics
                .Where(t => t.Slug == created.Data)
                .Select(t => t.Id)
                .FirstAsync();

            lesson.DiscussionTopicId = topicId;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_DISCUSSION_CREATED", actorId,
                $"Topic #{topicId} '{created.Data}' rattaché au mini-cours #{lesson.Id} '{lesson.Slug}'.");

            return ServiceResult<string>.Ok("Discussion créée.", created.Data);
        }

        public async Task<LessonDetail?> GetBySlug(string slug, ContentViewer viewer, bool includeDrafts)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            // Mini-cours (ou module porteur) non publié d'un tiers : introuvable (cf. ContentVisibility).
            Lesson? lesson = await _context.Lessons
                .AsNoTracking()
                .Include(l => l.Author)
                .Include(l => l.Module)
                .Include(l => l.ContentBlocks)
                .Where(ContentVisibility.Lessons(viewer))
                .FirstOrDefaultAsync(l => l.Slug == slug);

            if (lesson == null)
                return null;

            // Navigation parmi les mini-cours visibles du même module, dans l'ordre. Les non publiés
            // n'y figurent que sur demande ou quand on consulte soi-même un contenu non publié.
            bool withDrafts = includeDrafts
                              || lesson.Status != ContentStatus.Published
                              || lesson.Module.Status != ContentStatus.Published;
            List<(int Order, string Slug, string Title)> siblings = await _context.Lessons
                .AsNoTracking()
                .Where(l => l.ModuleId == lesson.ModuleId)
                .Where(ContentVisibility.Lessons(withDrafts ? viewer : ContentViewer.Anonymous))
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

            List<ContentBlockDto> contentBlocks = lesson.ContentBlocks
                .OrderBy(b => b.Order)
                .Select(LessonBlockBuilder.ToBlockDto)
                .ToList();

            (string? discussionSlug, int discussionModderCount) =
                await GetDiscussionInfo(lesson.DiscussionTopicId);

            return new LessonDetail(
                lesson.Id, lesson.Slug, lesson.ModuleId, lesson.Module.Slug, lesson.Title, lesson.Summary,
                lesson.BodyMarkdown, lesson.Order, lesson.ReadingMinutes, lesson.Difficulty, lesson.Status,
                lesson.Language, ToPreview(lesson.Author), lesson.CreatedAt, lesson.UpdatedAt,
                previous, next, discussionSlug, discussionModderCount, contentBlocks);
        }

        /// <summary>
        /// Slug du topic de discussion et nombre de participants distincts de rang ≥ MODDER
        /// (auteur du topic + auteurs des commentaires). Le rang n'étant pas traduisible en SQL,
        /// on projette les couples (userId, role) distincts côté base puis on filtre/dédoublonne
        /// en mémoire (volume borné par le nombre d'intervenants du fil).
        /// </summary>
        private async Task<(string? Slug, int ModderCount)> GetDiscussionInfo(int? discussionTopicId)
        {
            if (discussionTopicId is not { } topicId)
                return (null, 0);

            // Lien public de la page leçon : un fil supprimé ou repassé en brouillon n'est plus cité.
            var topic = await _context.Topics
                .AsNoTracking()
                .Where(ContentVisibility.Topics(ContentViewer.Anonymous))
                .Where(t => t.Id == topicId)
                .Select(t => new { t.Slug, t.Author.Id, t.Author.Role })
                .FirstOrDefaultAsync();

            if (topic == null)
                return (null, 0);

            var commenters = await _context.Comments
                .AsNoTracking()
                .Where(c => c.TopicId == topicId)
                .Select(c => new { c.Author.Id, c.Author.Role })
                .Distinct()
                .ToListAsync();

            int modderRank = Roles.Rank(Roles.Moddeur);
            HashSet<int> modderIds = new();
            if (Roles.Rank(topic.Role) >= modderRank)
                modderIds.Add(topic.Id);
            foreach (var c in commenters)
                if (Roles.Rank(c.Role) >= modderRank)
                    modderIds.Add(c.Id);

            return (topic.Slug, modderIds.Count);
        }

        // --- Versions : délégué à ILessonVersioningService (contrat ILessonService inchangé) ---

        public Task<ServiceResult<IReadOnlyList<LessonVersionListItem>>> GetVersions(ContentViewer viewer, int lessonId) =>
            _versioningService.GetVersions(viewer, lessonId);

        public Task<ServiceResult<LessonVersionDetail>> GetVersion(ContentViewer viewer, int lessonId, int versionNumber) =>
            _versioningService.GetVersion(viewer, lessonId, versionNumber);

        public Task<ServiceResult> RestoreVersion(int actorId, string? actorRole, int lessonId, int versionNumber) =>
            _versioningService.RestoreVersion(actorId, actorRole, lessonId, versionNumber);

        private static UserPreview ToPreview(Domain.Entities.Users.User user) =>
            new(user.Id, user.Slug, user.Username, user.PdpPath, user.Role, user.SupporterSince);
    }
}
