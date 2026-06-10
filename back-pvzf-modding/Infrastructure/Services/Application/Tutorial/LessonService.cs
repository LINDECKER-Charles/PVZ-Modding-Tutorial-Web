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
    public class LessonService : ILessonService
    {
        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IAuditLogger _auditLogger;
        private readonly ITopicService _topicService;
        private readonly IFileUploadService _fileUploadService;

        public LessonService(AppDbContext context, ISlugService slugService, IAuditLogger auditLogger, ITopicService topicService, IFileUploadService fileUploadService)
        {
            _context = context;
            _slugService = slugService;
            _auditLogger = auditLogger;
            _topicService = topicService;
            _fileUploadService = fileUploadService;
        }

        public async Task<ServiceResult<string>> Create(int actorId, string? actorRole, int moduleId, CreateLessonRequest req)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<string>.Fail("Réservé aux modeurs.");

            // Langue par défaut du module = pré-remplissage si la requête ne précise pas de langue.
            string? moduleLanguage = await _context.Modules
                .Where(m => m.Id == moduleId)
                .Select(m => m.Language)
                .FirstOrDefaultAsync();
            if (moduleLanguage == null)
                return ServiceResult<string>.Fail("Module introuvable.");

            // PP-T3 : langue portée par le mini-cours. Absente -> défaut = langue du module.
            string language = req.Language is { } reqLang
                ? SupportedLanguages.Canonical(reqLang) ?? string.Empty
                : (SupportedLanguages.Canonical(moduleLanguage) ?? SupportedLanguages.Default);
            if (string.IsNullOrEmpty(language))
                return ServiceResult<string>.Fail("Langue non supportée.");

            string title = (req.Title ?? string.Empty).Trim();
            string? metaError = ValidateLessonMeta(title, req.Summary, out string? summary);
            if (metaError != null)
                return ServiceResult<string>.Fail(metaError);

            string? difficultyError = ValidateDifficulty(req.Difficulty);
            if (difficultyError != null)
                return ServiceResult<string>.Fail(difficultyError);

            string? blocksError = BuildBlocks(req.Blocks, req.BodyMarkdown,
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

            Lesson? lesson = await _context.Lessons
                .Include(l => l.ContentBlocks)
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.Fail("Mini-cours introuvable.");

            string title = req.Title != null ? req.Title.Trim() : lesson.Title;
            string? rawSummary = req.Summary ?? lesson.Summary;

            string? metaError = ValidateLessonMeta(title, rawSummary, out string? summary);
            if (metaError != null)
                return ServiceResult.Fail(metaError);

            string? difficultyError = ValidateDifficulty(req.Difficulty);
            if (difficultyError != null)
                return ServiceResult.Fail(difficultyError);

            // Reconstruction des blocs uniquement si la requête en fournit (rebuild atomique).
            bool rebuildBlocks = req.Blocks != null || req.BodyMarkdown != null;
            List<ContentBlock>? newBlocks = null;
            string? newBodyText = null;
            if (rebuildBlocks)
            {
                string? blocksError = BuildBlocks(req.Blocks, req.BodyMarkdown,
                    out newBlocks, out newBodyText);
                if (blocksError != null)
                    return ServiceResult.Fail(blocksError);
            }

            bool justPublished = req.Status == ContentStatus.Published
                                 && lesson.Status != ContentStatus.Published;

            // Snapshot de l'état COURANT avant application du nouvel état (historique des versions).
            await SnapshotLesson(lesson, actorId);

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
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.Fail("Mini-cours introuvable.");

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

        public async Task<ServiceResult<string>> CreateDiscussion(int actorId, string? actorRole, int lessonId)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<string>.Fail("Action non autorisée.");

            Lesson? lesson = await _context.Lessons
                .Include(l => l.Module)
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult<string>.Fail("Mini-cours introuvable.");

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

        public async Task<LessonDetail?> GetBySlug(string slug, string? actorRole, bool includeDrafts)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            bool canSeeDrafts = includeDrafts && TutorialContent.CanContribute(actorRole);

            Lesson? lesson = await _context.Lessons
                .AsNoTracking()
                .Include(l => l.Author)
                .Include(l => l.Module)
                .Include(l => l.ContentBlocks)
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

            List<ContentBlockDto> contentBlocks = lesson.ContentBlocks
                .OrderBy(b => b.Order)
                .Select(ToBlockDto)
                .ToList();

            (string? discussionSlug, int discussionModderCount) =
                await GetDiscussionInfo(lesson.DiscussionTopicId);

            IReadOnlyList<TranslationLink> translations = await GetLessonTranslations(lesson.TranslationGroupId, lesson.Id);

            return new LessonDetail(
                lesson.Id, lesson.Slug, lesson.ModuleId, lesson.Module.Slug, lesson.Title, lesson.Summary,
                lesson.BodyMarkdown, lesson.Order, lesson.ReadingMinutes, lesson.Difficulty, lesson.Status,
                lesson.Language, ToPreview(lesson.Author), lesson.CreatedAt, lesson.UpdatedAt,
                previous, next, discussionSlug, discussionModderCount, contentBlocks,
                lesson.TranslationGroupId, translations);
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

            var topic = await _context.Topics
                .AsNoTracking()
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

        // --- Traductions ---

        public async Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int lessonId, LinkTranslationRequest req)
        {
            Lesson? lesson = await _context.Lessons
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.Fail("Mini-cours introuvable.");

            if (!TutorialContent.CanContribute(actorRole) && lesson.AuthorId != actorId)
                return ServiceResult.Fail("Action non autorisée.");

            string? targetSlug = req.TargetSlug?.Trim();
            if (string.IsNullOrEmpty(targetSlug))
                return ServiceResult.Fail("Slug cible requis.");

            Lesson? target = await _context.Lessons
                .FirstOrDefaultAsync(l => l.Slug == targetSlug);
            if (target == null)
                return ServiceResult.Fail("Mini-cours cible introuvable.");

            if (target.Id == lesson.Id)
                return ServiceResult.Fail("Un mini-cours ne peut pas être lié à lui-même.");

            // PP-T3 : la langue est portée par le mini-cours. Refuser deux items de même langue.
            if (string.Equals(lesson.Language, target.Language, StringComparison.OrdinalIgnoreCase))
                return ServiceResult.Fail("Impossible de lier deux mini-cours de la même langue.");

            Guid group = target.TranslationGroupId ?? lesson.TranslationGroupId ?? Guid.NewGuid();

            // Intégrité du groupe : aucune autre langue en double parmi les membres existants des
            // deux groupes fusionnés (hors les deux items courants déjà testés entre eux).
            string? conflict = await FindLanguageConflictAsync(group, lesson, target);
            if (conflict != null)
                return ServiceResult.Fail($"Le groupe de traduction contient déjà une version en '{conflict}'.");

            lesson.TranslationGroupId = group;
            target.TranslationGroupId = group;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_TRANSLATION_LINKED", actorId,
                $"Mini-cours #{lesson.Id} '{lesson.Slug}' lié à #{target.Id} '{target.Slug}' (groupe {group}).");

            return ServiceResult.Ok("Traduction liée.");
        }

        public async Task<IReadOnlyList<TranslationLink>?> ListTranslations(string slug, int? actorId, string? actorRole)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            var lesson = await _context.Lessons
                .AsNoTracking()
                .Where(l => l.Slug == slug)
                .Select(l => new { l.Id, l.TranslationGroupId, l.Status, l.AuthorId, ModuleStatus = l.Module.Status })
                .FirstOrDefaultAsync();

            if (lesson == null)
                return null;

            // Visibilité : un appelant MODDER+ ou l'auteur du mini-cours voit aussi les brouillons.
            bool includeDrafts = TutorialContent.CanContribute(actorRole) || (actorId is { } id && lesson.AuthorId == id);

            if (!includeDrafts &&
                (lesson.Status != ContentStatus.Published || lesson.ModuleStatus != ContentStatus.Published))
                return null;

            return await GetLessonTranslations(lesson.TranslationGroupId, lesson.Id, includeDrafts);
        }

        /// <summary>
        /// Autres mini-cours partageant le même groupe de traduction non-null, soi-même exclu.
        /// Par défaut seulement les versions PUBLIÉES ; <paramref name="includeDrafts"/> lève le filtre
        /// (appelant MODDER+/auteur). La langue exposée est celle du module porteur. Groupe null -> liste vide.
        /// </summary>
        private async Task<IReadOnlyList<TranslationLink>> GetLessonTranslations(Guid? groupId, int selfId, bool includeDrafts = false)
        {
            if (groupId is not { } group)
                return Array.Empty<TranslationLink>();

            return await _context.Lessons
                .AsNoTracking()
                .Where(l => l.TranslationGroupId == group && l.Id != selfId &&
                            (includeDrafts || l.Status == ContentStatus.Published))
                .Select(l => new TranslationLink(l.Language, l.Slug, l.Title))
                .ToListAsync();
        }

        /// <summary>
        /// Duplique le mini-cours <paramref name="lessonId"/> dans <paramref name="targetLanguage"/>
        /// (PP-T3) : nouvelle leçon brouillon, même groupe de traduction (créé sur la source si
        /// absent), blocs copiés dans l'ordre, slug régénéré, auteur = appelant. Refuse si une
        /// version existe déjà dans la langue cible. MODDER+ ou auteur de la source.
        /// </summary>
        public async Task<ServiceResult<CreatedLessonTranslation>> Translate(
            int actorId, string? actorRole, int lessonId, string? targetLanguage)
        {
            Lesson? source = await _context.Lessons
                .Include(l => l.ContentBlocks)
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (source == null)
                return ServiceResult<CreatedLessonTranslation>.Fail("Mini-cours introuvable.");

            if (!TutorialContent.CanContribute(actorRole) && source.AuthorId != actorId)
                return ServiceResult<CreatedLessonTranslation>.Fail("Action non autorisée.");

            string? language = SupportedLanguages.Canonical(targetLanguage);
            if (language == null)
                return ServiceResult<CreatedLessonTranslation>.Fail("Langue cible non supportée.");

            if (string.Equals(source.Language, language, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<CreatedLessonTranslation>.Fail("Le mini-cours est déjà dans cette langue.");

            // Unicité par langue dans le groupe : refuse si une version existe déjà dans la cible.
            if (source.TranslationGroupId is { } existingGroup &&
                await _context.Lessons.AnyAsync(l =>
                    l.TranslationGroupId == existingGroup && l.Language == language))
                return ServiceResult<CreatedLessonTranslation>.Fail("Une version existe déjà dans cette langue.");

            // Crée le groupe sur la source si absent (et l'assigne aussi à la source).
            Guid group = source.TranslationGroupId ?? Guid.NewGuid();
            source.TranslationGroupId = group;

            string slug = await _slugService.GenerateUniqueLessonSlugAsync(source.Title);

            int nextOrder = await _context.Lessons
                .Where(l => l.ModuleId == source.ModuleId)
                .Select(l => (int?)l.Order)
                .MaxAsync() ?? -1;

            // Copie ordonnée des blocs (nouvelles entités, sans Id ni LessonId : EF les rattache).
            List<ContentBlock> copiedBlocks = source.ContentBlocks
                .OrderBy(b => b.Order)
                .Select((b, idx) => CloneBlock(b, idx))
                .ToList();

            Lesson copy = new()
            {
                ModuleId = source.ModuleId,
                Slug = slug,
                Title = source.Title,
                Summary = source.Summary,
                Language = language,
                BodyMarkdown = source.BodyMarkdown,
                Order = nextOrder + 1,
                Status = ContentStatus.Draft,
                ReadingMinutes = source.ReadingMinutes,
                Difficulty = source.Difficulty,
                TranslationGroupId = group,
                AuthorId = actorId,
                CreatedAt = DateTime.UtcNow,
                ContentBlocks = copiedBlocks
            };

            _context.Lessons.Add(copy);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_TRANSLATION_CREATED", actorId,
                $"Mini-cours #{copy.Id} '{slug}' ({language}) dupliqué depuis #{source.Id} '{source.Slug}' (groupe {group}).");

            return ServiceResult<CreatedLessonTranslation>.Ok("Traduction créée.",
                new CreatedLessonTranslation(copy.Id, copy.Slug, copy.Language));
        }

        /// <summary>
        /// Cherche une langue déjà présente (hors <paramref name="a"/>/<paramref name="b"/>) dans le
        /// groupe fusionné qui entrerait en collision avec la langue de <paramref name="a"/> ou
        /// <paramref name="b"/>. Retourne le code en conflit, ou null si le groupe reste cohérent.
        /// </summary>
        private async Task<string?> FindLanguageConflictAsync(Guid group, Lesson a, Lesson b)
        {
            List<string> existing = await _context.Lessons
                .AsNoTracking()
                .Where(l => l.TranslationGroupId == group && l.Id != a.Id && l.Id != b.Id)
                .Select(l => l.Language)
                .ToListAsync();

            foreach (string lang in existing)
                if (string.Equals(lang, a.Language, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(lang, b.Language, StringComparison.OrdinalIgnoreCase))
                    return lang;

            return null;
        }

        /// <summary>Copie un <see cref="ContentBlock"/> en bloc neuf (sans Id/LessonId) pour duplication.</summary>
        private static ContentBlock CloneBlock(ContentBlock b, int order) => new()
        {
            Order = order,
            Type = b.Type,
            Markdown = b.Markdown,
            Code = b.Code,
            Language = b.Language,
            FileName = b.FileName,
            ImagesJson = b.ImagesJson,
            VideoProvider = b.VideoProvider,
            VideoUrl = b.VideoUrl,
            VideoId = b.VideoId,
            VideoTitle = b.VideoTitle,
            CalloutVariant = b.CalloutVariant,
            Heading = b.Heading,
            CompareBeforeUrl = b.CompareBeforeUrl,
            CompareAfterUrl = b.CompareAfterUrl,
            CompareBeforeLabel = b.CompareBeforeLabel,
            CompareAfterLabel = b.CompareAfterLabel,
            CompareBeforeAlt = b.CompareBeforeAlt,
            CompareAfterAlt = b.CompareAfterAlt
        };

        // --- Versions ---

        public async Task<ServiceResult<IReadOnlyList<LessonVersionListItem>>> GetVersions(string? actorRole, int lessonId)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<IReadOnlyList<LessonVersionListItem>>.Fail("Réservé aux modeurs.");

            if (!await _context.Lessons.AnyAsync(l => l.Id == lessonId))
                return ServiceResult<IReadOnlyList<LessonVersionListItem>>.Fail("Mini-cours introuvable.");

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

        public async Task<ServiceResult<LessonVersionDetail>> GetVersion(string? actorRole, int lessonId, int versionNumber)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<LessonVersionDetail>.Fail("Réservé aux modeurs.");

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
                .FirstOrDefaultAsync(l => l.Id == lessonId);
            if (lesson == null)
                return ServiceResult.Fail("Mini-cours introuvable.");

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
                .Select((b, idx) => FromBlockDto(b, idx))
                .ToList();

            _context.ContentBlocks.RemoveRange(lesson.ContentBlocks);
            lesson.ContentBlocks = restored;
            string bodyText = BodyTextFromBlocks(restored);
            lesson.BodyMarkdown = bodyText;
            lesson.ReadingMinutes = TutorialContent.EstimateReadingMinutes(bodyText);
            lesson.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("LESSON_VERSION_RESTORED", actorId,
                $"Mini-cours #{lesson.Id} '{lesson.Slug}' restauré à la version #{versionNumber}.");

            return ServiceResult.Ok("Version restaurée.");
        }

        /// <summary>
        /// Capture l'état courant du mini-cours (titre/résumé/difficulté + blocs ordonnés sérialisés)
        /// comme nouvelle <see cref="LessonVersion"/>, numéro incrémenté. Suppose les blocs chargés.
        /// </summary>
        private async Task SnapshotLesson(Lesson lesson, int editorId)
        {
            int lastVersion = await _context.LessonVersions
                .Where(v => v.LessonId == lesson.Id)
                .Select(v => (int?)v.VersionNumber)
                .MaxAsync() ?? 0;

            List<ContentBlockDto> blocks = lesson.ContentBlocks
                .OrderBy(b => b.Order)
                .Select(ToBlockDto)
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

        /// <summary>Reconstruit un <see cref="ContentBlock"/> persistant depuis un DTO de snapshot.</summary>
        private static ContentBlock FromBlockDto(ContentBlockDto b, int order) => new()
        {
            Order = order,
            Type = b.Type,
            Markdown = b.Markdown,
            Code = b.Code,
            Language = b.Language,
            FileName = b.FileName,
            VideoProvider = b.VideoProvider,
            VideoUrl = b.VideoUrl,
            VideoId = b.VideoId,
            VideoTitle = b.VideoTitle,
            CalloutVariant = b.CalloutVariant,
            Heading = b.Heading,
            ImagesJson = b.Images is { Count: > 0 } ? LessonContentSerializer.SerializeImages(b.Images) : null,
            CompareBeforeUrl = b.Compare?.BeforeUrl,
            CompareAfterUrl = b.Compare?.AfterUrl,
            CompareBeforeLabel = b.Compare?.BeforeLabel,
            CompareAfterLabel = b.Compare?.AfterLabel,
            CompareBeforeAlt = b.Compare?.BeforeAlt,
            CompareAfterAlt = b.Compare?.AfterAlt
        };

        /// <summary>Texte cumulé (markdown/code) d'une liste de blocs, pour durée de lecture et colonne dépréciée.</summary>
        private static string BodyTextFromBlocks(IEnumerable<ContentBlock> blocks)
        {
            IEnumerable<string> parts = blocks
                .OrderBy(b => b.Order)
                .Select(b => b.Type switch
                {
                    ContentBlockType.Markdown => b.Markdown,
                    ContentBlockType.Callout => b.Markdown,
                    ContentBlockType.Code => b.Code,
                    _ => null
                })
                .Where(s => !string.IsNullOrEmpty(s))
                .Select(s => s!);

            return string.Join("\n\n", parts);
        }

        // --- Helpers ---

        private static string? ValidateLessonMeta(string title, string? rawSummary, out string? summary)
        {
            summary = string.IsNullOrWhiteSpace(rawSummary) ? null : rawSummary.Trim();

            if (title.Length < TutorialContent.TitleMinLength || title.Length > TutorialContent.LessonTitleMaxLength)
                return $"Le titre doit contenir entre {TutorialContent.TitleMinLength} et {TutorialContent.LessonTitleMaxLength} caractères.";

            if (summary != null && summary.Length > TutorialContent.LessonSummaryMaxLength)
                return $"Le résumé ne peut pas dépasser {TutorialContent.LessonSummaryMaxLength} caractères.";

            return null;
        }

        private static string? ValidateDifficulty(int? difficulty)
        {
            if (difficulty.HasValue &&
                (difficulty.Value < TutorialContent.MinDifficulty || difficulty.Value > TutorialContent.MaxDifficulty))
                return $"La difficulté doit être comprise entre {TutorialContent.MinDifficulty} et {TutorialContent.MaxDifficulty}.";

            return null;
        }

        /// <summary>
        /// Valide et construit la liste ordonnée de <see cref="ContentBlock"/> depuis la requête.
        /// Si <paramref name="inputs"/> est null, retombe sur un unique bloc markdown legacy
        /// construit depuis <paramref name="legacyBody"/>. <paramref name="bodyText"/> agrège le
        /// texte markdown/code des blocs (pour l'estimation de durée et la colonne dépréciée).
        /// Retourne un message d'erreur de validation, ou null si tout est valide.
        /// </summary>
        private static string? BuildBlocks(
            List<ContentBlockInput>? inputs, string? legacyBody,
            out List<ContentBlock> blocks, out string bodyText)
        {
            blocks = new List<ContentBlock>();
            bodyText = string.Empty;

            // Compatibilité ascendante : pas de blocs fournis -> un seul bloc markdown legacy.
            if (inputs == null)
            {
                string body = (legacyBody ?? string.Empty).Trim();
                if (body.Length == 0)
                    return "Le corps ne peut pas être vide.";
                if (body.Length > TutorialContent.BodyMaxLength)
                    return $"Le corps ne peut pas dépasser {TutorialContent.BodyMaxLength} caractères.";

                blocks.Add(new ContentBlock { Order = 0, Type = ContentBlockType.Markdown, Markdown = body });
                bodyText = body;
                return null;
            }

            if (inputs.Count == 0)
                return "Le mini-cours doit contenir au moins un bloc de contenu.";

            if (inputs.Count > TutorialContent.MaxBlocksPerLesson)
                return $"Un mini-cours ne peut pas dépasser {TutorialContent.MaxBlocksPerLesson} blocs.";

            List<string> textParts = new();

            for (int i = 0; i < inputs.Count; i++)
            {
                ContentBlockInput input = inputs[i];
                ContentBlock block = new() { Order = i, Type = input.Type };

                switch (input.Type)
                {
                    case ContentBlockType.Markdown:
                    {
                        string markdown = (input.Markdown ?? string.Empty).Trim();
                        if (markdown.Length == 0)
                            return $"Bloc #{i + 1} : le markdown ne peut pas être vide.";
                        block.Markdown = markdown;
                        textParts.Add(markdown);
                        break;
                    }
                    case ContentBlockType.Code:
                    {
                        if (input.Code == null || input.Code.Length == 0)
                            return $"Bloc #{i + 1} : le code ne peut pas être vide.";

                        string language = string.IsNullOrWhiteSpace(input.Language)
                            ? TutorialContent.DefaultCodeLanguage
                            : input.Language.Trim().ToLowerInvariant();
                        if (!TutorialContent.AllowedCodeLanguages.Contains(language))
                            return $"Bloc #{i + 1} : langage de code non supporté ('{language}').";

                        block.Code = input.Code;
                        block.Language = language;
                        block.FileName = string.IsNullOrWhiteSpace(input.FileName) ? null : input.FileName.Trim();
                        textParts.Add(input.Code);
                        break;
                    }
                    case ContentBlockType.Video:
                    {
                        if (input.VideoProvider is not { } provider)
                            return $"Bloc #{i + 1} : un fournisseur vidéo (youtube/vimeo) est requis.";

                        if (string.IsNullOrWhiteSpace(input.VideoTitle))
                            return $"Bloc #{i + 1} : un titre de vidéo est requis (accessibilité).";

                        if (!VideoEmbedParser.TryParse(provider, input.VideoUrl, out VideoEmbed embed))
                            return $"Bloc #{i + 1} : URL vidéo invalide ou non reconnue pour {provider}.";

                        block.VideoProvider = embed.Provider;
                        block.VideoId = embed.VideoId;
                        block.VideoUrl = embed.CanonicalUrl;
                        block.VideoTitle = input.VideoTitle.Trim();
                        break;
                    }
                    case ContentBlockType.Callout:
                    {
                        string variant = (input.CalloutVariant ?? string.Empty).Trim().ToLowerInvariant();
                        if (variant.Length == 0)
                            return $"Bloc #{i + 1} : une variante de callout est requise.";
                        if (!TutorialContent.AllowedCalloutVariants.Contains(variant))
                            return $"Bloc #{i + 1} : variante de callout non supportée ('{variant}').";

                        string markdown = (input.Markdown ?? string.Empty).Trim();
                        if (markdown.Length == 0)
                            return $"Bloc #{i + 1} : le contenu du callout ne peut pas être vide.";

                        block.CalloutVariant = variant;
                        block.Heading = string.IsNullOrWhiteSpace(input.Heading) ? null : input.Heading.Trim();
                        block.Markdown = markdown;
                        textParts.Add(markdown);
                        break;
                    }
                    case ContentBlockType.Image:
                    {
                        string? imageError = BuildImageBlock(input, i, expectedCount: 1, block);
                        if (imageError != null)
                            return imageError;
                        break;
                    }
                    case ContentBlockType.Gallery:
                    {
                        string? galleryError = BuildImageBlock(input, i, expectedCount: null, block);
                        if (galleryError != null)
                            return galleryError;
                        break;
                    }
                    case ContentBlockType.Compare:
                    {
                        if (input.Compare is not { } compare)
                            return $"Bloc #{i + 1} : un objet 'compare' (beforeUrl/afterUrl) est requis.";

                        if (!TutorialContent.IsAllowedMediaUrl(compare.BeforeUrl))
                            return $"Bloc #{i + 1} : 'beforeUrl' invalide (https + hôte autorisé ou média auto-hébergé requis).";
                        if (!TutorialContent.IsAllowedMediaUrl(compare.AfterUrl))
                            return $"Bloc #{i + 1} : 'afterUrl' invalide (https + hôte autorisé ou média auto-hébergé requis).";

                        // a11y/SEO (feature 02) : un texte alternatif explicite est requis pour chaque
                        // côté du compare. Pas de repli sur le label (sémantiquement distinct : overlay
                        // visuel ≠ description de l'image).
                        string? beforeAlt = TrimToNull(compare.BeforeAlt, TutorialContent.MediaAltMaxLength);
                        if (beforeAlt == null)
                            return $"Bloc #{i + 1} : un texte alternatif (beforeAlt) est requis pour l'image « avant » (accessibilité).";
                        string? afterAlt = TrimToNull(compare.AfterAlt, TutorialContent.MediaAltMaxLength);
                        if (afterAlt == null)
                            return $"Bloc #{i + 1} : un texte alternatif (afterAlt) est requis pour l'image « après » (accessibilité).";

                        block.CompareBeforeUrl = compare.BeforeUrl.Trim();
                        block.CompareAfterUrl = compare.AfterUrl.Trim();
                        block.CompareBeforeLabel = TrimToNull(compare.BeforeLabel, TutorialContent.CompareLabelMaxLength);
                        block.CompareAfterLabel = TrimToNull(compare.AfterLabel, TutorialContent.CompareLabelMaxLength);
                        block.CompareBeforeAlt = beforeAlt;
                        block.CompareAfterAlt = afterAlt;
                        break;
                    }
                    default:
                        return $"Bloc #{i + 1} : type de bloc inconnu.";
                }

                blocks.Add(block);
            }

            bodyText = string.Join("\n\n", textParts);
            if (bodyText.Length > TutorialContent.BodyMaxLength)
                return $"Le contenu cumulé ne peut pas dépasser {TutorialContent.BodyMaxLength} caractères.";

            return null;
        }

        /// <summary>
        /// Construit un bloc image/galerie depuis <paramref name="input"/>.Images. <paramref name="expectedCount"/>
        /// = 1 force exactement une image (type image) ; null applique la borne galerie (1..12).
        /// Chaque URL est validée (https + hôte autorisé ou média auto-hébergé) et un <c>alt</c> est
        /// requis (repli sur la légende) pour l'accessibilité. Sérialise dans <c>ImagesJson</c>.
        /// </summary>
        private static string? BuildImageBlock(ContentBlockInput input, int i, int? expectedCount, ContentBlock block)
        {
            IReadOnlyList<MediaImage> images = input.Images ?? Array.Empty<MediaImage>();

            if (images.Count == 0)
                return $"Bloc #{i + 1} : au moins une image est requise.";

            if (expectedCount is { } exact && images.Count != exact)
                return $"Bloc #{i + 1} : un bloc image doit contenir exactement {exact} image.";

            if (expectedCount == null && images.Count > TutorialContent.MaxGalleryImages)
                return $"Bloc #{i + 1} : une galerie ne peut pas dépasser {TutorialContent.MaxGalleryImages} images.";

            List<MediaImage> normalized = new(images.Count);
            for (int j = 0; j < images.Count; j++)
            {
                MediaImage image = images[j];
                if (!TutorialContent.IsAllowedMediaUrl(image.Url))
                    return $"Bloc #{i + 1}, image #{j + 1} : URL invalide (https + hôte autorisé ou média auto-hébergé requis).";

                string? caption = TrimToNull(image.Caption, TutorialContent.MediaCaptionMaxLength);
                // a11y/SEO (feature 02) : alt explicite OBLIGATOIRE (refusé si vide/blanc). Pas de repli
                // sur la légende : caption (visible) et alt (description a11y) sont sémantiquement distincts.
                string? alt = TrimToNull(image.Alt, TutorialContent.MediaAltMaxLength);
                if (alt == null)
                    return $"Bloc #{i + 1}, image #{j + 1} : un texte alternatif (alt) est requis (accessibilité).";

                // Conserve srcset/dimensions fournis par l'upload (dérivés WebP), s'ils sont présents.
                normalized.Add(new MediaImage(
                    image.Url.Trim(), caption, alt,
                    TrimToNull(image.Srcset, int.MaxValue),
                    image.Width is > 0 ? image.Width : null,
                    image.Height is > 0 ? image.Height : null));
            }

            block.ImagesJson = LessonContentSerializer.SerializeImages(normalized);
            return null;
        }

        private static string? TrimToNull(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            string trimmed = value.Trim();
            return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
        }

        private static ContentBlockDto ToBlockDto(ContentBlock b)
        {
            IReadOnlyList<MediaImage>? images = b.Type is ContentBlockType.Image or ContentBlockType.Gallery
                ? LessonContentSerializer.DeserializeImages(b.ImagesJson)
                : null;

            CompareMedia? compare = b.Type == ContentBlockType.Compare && b.CompareBeforeUrl != null && b.CompareAfterUrl != null
                ? new CompareMedia(b.CompareBeforeUrl, b.CompareAfterUrl, b.CompareBeforeLabel, b.CompareAfterLabel,
                    b.CompareBeforeAlt, b.CompareAfterAlt)
                : null;

            return new ContentBlockDto(
                b.Id, b.Order, b.Type, b.Markdown, b.Code, b.Language, b.FileName,
                b.VideoProvider, b.VideoUrl, b.VideoId, b.VideoTitle,
                b.CalloutVariant, b.Heading, images, compare);
        }

        private static UserPreview ToPreview(Domain.Entities.Users.User user) =>
            new(user.Id, user.Slug, user.Username, user.PdpPath, user.Role, user.SupporterSince);
    }
}
