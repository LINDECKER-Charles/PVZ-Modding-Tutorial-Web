using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Implémentation de la duplication locale d'un module (feature 37) : clonage profond
    /// (leçons + blocs ordonnés), copie physique des fichiers médias référencés et réécriture
    /// de leurs URLs, statut Draft forcé, transactionnel avec rollback best-effort des médias.
    /// </summary>
    public class ModuleDuplicationService : IModuleDuplicationService
    {
        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditLogger _audit;
        private readonly ModuleMediaTransfer _media;

        public ModuleDuplicationService(
            AppDbContext context,
            ISlugService slugService,
            IFileUploadService fileUpload,
            IImageProcessingService imageProcessing,
            IWebHostEnvironment env,
            IAuditLogger audit)
        {
            _context = context;
            _slugService = slugService;
            _env = env;
            _audit = audit;
            _media = new ModuleMediaTransfer(fileUpload, imageProcessing);
        }

        public async Task<ServiceResult<string>> DuplicateModuleAsync(
            int actorId, string? actorRole, int sourceModuleId, CancellationToken ct = default)
        {
            // Charge la source (AsNoTracking : copie pure, aucune mutation de la source) avec ses
            // leçons + blocs ordonnés.
            // Brouillon d'un tiers : introuvable ; seuls les mini-cours visibles de l'appelant sont
            // copiés (cf. ContentVisibility) — une duplication ne doit pas exfiltrer un brouillon.
            ContentViewer viewer = ContentViewer.Of(actorId, actorRole);
            Module? source = await _context.Modules
                .AsNoTracking()
                .Where(ContentVisibility.Modules(viewer))
                .FirstOrDefaultAsync(m => m.Id == sourceModuleId, ct);
            if (source == null)
                return ServiceResult<string>.NotFound("Module introuvable.");

            source.Lessons = await _context.Lessons
                .AsNoTracking()
                .Where(l => l.ModuleId == source.Id)
                .Where(ContentVisibility.Lessons(viewer))
                .Include(l => l.ContentBlocks)
                .ToListAsync(ct);

            // MODDER+ ou auteur de la source.
            if (!TutorialContent.CanContribute(actorRole) && source.AuthorId != actorId)
                return ServiceResult<string>.Fail("Action non autorisée.");

            // La copie conserve la langue de la source ; l'utilisateur la changera ensuite via l'édition.
            string language = source.Language;

            string slug = await _slugService.GenerateUniqueModuleSlugAsync(source.Title);
            int nextOrder = await _context.Modules
                .Where(m => m.Language == language)
                .Select(m => (int?)m.Order)
                .MaxAsync(ct) ?? -1;

            var writtenMedia = new List<string>(); // chemins copiés (rollback best-effort)

            await using var tx = await _context.Database.BeginTransactionAsync(ct);
            try
            {
                // 1) Copie physique des fichiers médias référencés par la source -> table de remappage
                //    nom de fichier -> nouveau chemin servi (indépendance : chaque module a ses fichiers).
                Dictionary<string, string> mediaMap = await CloneModuleMediaAsync(source, actorId, writtenMedia);

                // 2) Construit la copie (Draft forcé, même langue, auteur = appelant) avec ses leçons + blocs.
                Module copy = new()
                {
                    Slug = slug,
                    Title = source.Title,
                    Summary = source.Summary,
                    Language = language,
                    Order = nextOrder + 1,
                    Status = ContentStatus.Draft, // forcé, non contournable
                    AuthorId = actorId,
                    CreatedAt = DateTime.UtcNow
                };

                // Slugs régénérés. GenerateUniqueLessonSlugAsync ne voit pas les leçons de ce même
                // batch non encore persistées : on dédoublonne localement (deux leçons de même titre).
                var usedSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Lesson sourceLesson in source.Lessons.OrderBy(l => l.Order))
                {
                    string lessonSlug = await _slugService.GenerateUniqueLessonSlugAsync(sourceLesson.Title, ct);
                    while (!usedSlugs.Add(lessonSlug))
                        lessonSlug = $"{lessonSlug}-{Guid.NewGuid():N}".Substring(0, Math.Min(90, lessonSlug.Length + 9));
                    copy.Lessons.Add(CloneLessonEntity(actorId, sourceLesson, lessonSlug, language, mediaMap));
                }

                _context.Modules.Add(copy);

                await _context.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);

                await _audit.LogAsync("MODULE_DUPLICATED", actorId,
                    $"Module #{copy.Id} '{slug}' dupliqué depuis #{source.Id} '{source.Slug}' " +
                    $"({copy.Lessons.Count} leçon(s), {writtenMedia.Count} média(s)).");

                return ServiceResult<string>.Ok("Module dupliqué.", slug);
            }
            catch (TransferException ex)
            {
                await tx.RollbackAsync(ct);
                await _media.DeleteMediaBestEffortAsync(writtenMedia);
                return ServiceResult<string>.Fail(ex.Message);
            }
            catch (Exception)
            {
                await tx.RollbackAsync(ct);
                await _media.DeleteMediaBestEffortAsync(writtenMedia);
                throw;
            }
        }

        /// <summary>
        /// Copie physiquement chaque fichier média auto-hébergé référencé par les blocs de la source
        /// (lus depuis <c>wwwroot</c>) et construit la table de remappage ancien chemin relatif ->
        /// nouveau chemin servi. Les médias introuvables sur disque sont ignorés (l'URL d'origine
        /// reste alors inchangée dans la copie : pas de référence cassée nouvelle). Indépendance des
        /// modules : chaque version possède ses propres fichiers.
        /// </summary>
        private Task<Dictionary<string, string>> CloneModuleMediaAsync(
            Module source, int actorId, List<string> writtenMedia)
            => CloneBlocksMediaAsync(
                source.Lessons.SelectMany(l => l.ContentBlocks), actorId, writtenMedia);

        /// <summary>
        /// Variante mono-leçon de <see cref="CloneModuleMediaAsync"/> : copie physiquement les médias
        /// référencés par <paramref name="blocks"/> et construit la table de remappage nom de fichier
        /// -> nouveau chemin servi. Partagée par le clonage de module et de mini-cours.
        /// </summary>
        private async Task<Dictionary<string, string>> CloneBlocksMediaAsync(
            IEnumerable<ContentBlock> blocks, int actorId, List<string> writtenMedia)
        {
            // Remappage par NOM DE FICHIER (indépendant du schéma de chemin, hérité ou par
            // utilisateur, feature 40) : la réécriture des références retrouve un média via son nom.
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // Chemins relatifs uniques (forum/lesson, ancien ou nouveau schéma) référencés par les blocs.
            IReadOnlyCollection<string> references = UploadReferenceScanner.Scan(
                blocks.SelectMany(b => new[] { b.ImagesJson, b.CompareBeforeUrl, b.CompareAfterUrl }));

            foreach (string relativePath in references)
            {
                string fileName = Path.GetFileName(relativePath);
                string ext = Path.GetExtension(fileName).ToLowerInvariant();
                if (string.IsNullOrEmpty(fileName) || map.ContainsKey(fileName)
                    || !ModuleArchiveCodec.AllowedMediaExtensions.Contains(ext))
                    continue;

                if (!UploadPaths.TryResolve(_env.WebRootPath, relativePath, out string fullPath)
                    || !File.Exists(fullPath))
                    continue; // hors uploads/ ou source absente : on laisse l'URL d'origine telle quelle

                byte[] content = await File.ReadAllBytesAsync(fullPath);
                string servedPath = await _media.CopyMediaBytesAsync(content, fileName, actorId, writtenMedia);
                map[fileName] = servedPath;
            }

            return map;
        }

        /// <summary>
        /// Clone une leçon DB en leçon neuve (brouillon, langue cible, slug régénéré, auteur =
        /// appelant) avec ses blocs ordonnés (URLs médias réécrites via <paramref name="mediaMap"/>).
        /// </summary>
        private static Lesson CloneLessonEntity(
            int actorId, Lesson source, string slug, string language,
            IReadOnlyDictionary<string, string> mediaMap)
        {
            Lesson copy = new()
            {
                Slug = slug,
                Title = source.Title,
                Summary = source.Summary,
                Language = language,
                BodyMarkdown = source.BodyMarkdown,
                Order = source.Order,
                Status = ContentStatus.Draft, // forcé
                ReadingMinutes = source.ReadingMinutes,
                Difficulty = source.Difficulty,
                AuthorId = actorId,
                CreatedAt = DateTime.UtcNow
            };

            foreach (ContentBlock block in source.ContentBlocks.OrderBy(b => b.Order))
                copy.ContentBlocks.Add(CloneBlockEntity(block, mediaMap));

            return copy;
        }

        /// <summary>
        /// Clone un <see cref="ContentBlock"/> DB en bloc neuf (sans Id/LessonId) en réécrivant les
        /// URLs médias via <paramref name="mediaMap"/> (même logique que <c>BuildBlock</c> côté
        /// import, mais source = entité DB plutôt que node d'export).
        /// </summary>
        private static ContentBlock CloneBlockEntity(ContentBlock b, IReadOnlyDictionary<string, string> mediaMap) => new()
        {
            Order = b.Order,
            Type = b.Type,
            Markdown = b.Markdown,
            Code = b.Code,
            Language = b.Language,
            FileName = b.FileName,
            ImagesJson = b.ImagesJson != null ? ModuleMediaTransfer.RewriteMediaUrls(b.ImagesJson, mediaMap) : null,
            VideoProvider = b.VideoProvider,
            VideoUrl = b.VideoUrl,
            VideoId = b.VideoId,
            VideoTitle = b.VideoTitle,
            CalloutVariant = b.CalloutVariant,
            Heading = b.Heading,
            CompareBeforeUrl = ModuleMediaTransfer.RewriteSingleUrl(b.CompareBeforeUrl, mediaMap),
            CompareAfterUrl = ModuleMediaTransfer.RewriteSingleUrl(b.CompareAfterUrl, mediaMap),
            CompareBeforeLabel = b.CompareBeforeLabel,
            CompareAfterLabel = b.CompareAfterLabel,
            CompareBeforeAlt = b.CompareBeforeAlt,
            CompareAfterAlt = b.CompareAfterAlt
        };
    }
}
