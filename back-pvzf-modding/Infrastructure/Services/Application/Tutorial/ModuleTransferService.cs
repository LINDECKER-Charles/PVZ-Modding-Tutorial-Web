using System.IO.Compression;
using System.Text;
using System.Text.Json;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Implémentation de l'export/import d'un module. Voir <see cref="IModuleTransferService"/>.
    ///
    /// Décisions clés :
    /// - Archive ZIP : <c>module.json</c> (indenté, camelCase) + <c>media/&lt;guid.ext&gt;</c>.
    /// - Médias collectés via <see cref="UploadReferenceScanner"/> sur ImagesJson + Compare*Url.
    /// - À l'import : écriture des médias via <see cref="IFileUploadService"/> (validation magic
    ///   number réutilisée), table de remappage ancien→nouveau chemin, réécriture des URLs.
    /// - TranslationKey remappée vers un Guid (nouveau, ou celui d'un module existant de même
    ///   slug+langue, partagé par clé).
    /// - Tout l'import dans une transaction EF ; rollback complet + suppression best-effort des
    ///   médias écrits en cas d'échec.
    /// </summary>
    public class ModuleTransferService : IModuleTransferService
    {
        // Version courante du schéma.
        // - 1.0 : langue portée par le module (ModuleNode.Language), leçons sans langue propre.
        // - 2.0 (PP-T3) : langue portée par chaque mini-cours (LessonNode.Language).
        // Feature 37 (mono-langue par module) : Module.Language redevient autoritative ; l'export
        // continue d'émettre la version 2.0 (langue du module reflétée sur chaque LessonNode, donc
        // structurellement identique) et l'import force la langue de chaque leçon = langue du module.
        // Les archives 1.x ET 2.x restent importables (cf. SupportedImportVersions / NormalizeLegacy).
        public const string SchemaVersion = "2.0";

        // Versions d'archive acceptées à l'import (rétro-compat). 1.0 = langue au niveau module ;
        // 2.0 = langue au niveau leçon. Dans les deux cas la langue du module est résolue puis
        // appliquée à toutes ses leçons (modèle mono-langue, feature 37).
        private static readonly string[] SupportedImportVersions = { "2.0", "1.0" };

        private const string LegacyLanguageSchemaVersion = "1.0";

        // --- Bornes de sécurité (ne jamais faire confiance au fichier importé) ---
        private const long MaxJsonBytes = 16 * 1024 * 1024;       // module.json décompressé
        private const long MaxMediaBytes = 8 * 1024 * 1024;        // par média (aligné tuto)
        private const int MaxModules = 50;
        private const int MaxLessonsPerModule = 200;
        private const int MaxMediaEntries = 500;

        private const string MediaFolder = "media";               // dossier dans le zip

        private static readonly string[] AllowedMediaExtensions =
            { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private readonly AppDbContext _context;
        private readonly ISlugService _slugService;
        private readonly IFileUploadService _fileUpload;
        private readonly IImageProcessingService _imageProcessing;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditLogger _audit;

        public ModuleTransferService(
            AppDbContext context,
            ISlugService slugService,
            IFileUploadService fileUpload,
            IImageProcessingService imageProcessing,
            IWebHostEnvironment env,
            IAuditLogger audit)
        {
            _context = context;
            _slugService = slugService;
            _fileUpload = fileUpload;
            _imageProcessing = imageProcessing;
            _env = env;
            _audit = audit;
        }

        // =========================================================================================
        // EXPORT
        // =========================================================================================

        public async Task<ServiceResult<ModuleExportFile>> ExportAsync(
            int actorId, string? actorRole, int moduleId, bool withTranslations)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<ModuleExportFile>.Fail("Réservé aux modeurs.");

            Module? root = await _context.Modules
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == moduleId);
            if (root == null)
                return ServiceResult<ModuleExportFile>.Fail("Module introuvable.");

            List<int> moduleIds = new() { root.Id };
            if (withTranslations && root.TranslationGroupId is { } group)
            {
                moduleIds = await _context.Modules
                    .AsNoTracking()
                    .Where(m => m.TranslationGroupId == group)
                    .Select(m => m.Id)
                    .ToListAsync();
            }

            List<Module> modules = await _context.Modules
                .AsNoTracking()
                .Where(m => moduleIds.Contains(m.Id))
                .Include(m => m.Lessons)
                    .ThenInclude(l => l.ContentBlocks)
                .ToListAsync();

            var nodes = new List<ModuleNode>(modules.Count);
            var mediaPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (Module module in modules.OrderBy(m => m.Order))
            {
                var lessonNodes = new List<LessonNode>();
                foreach (Lesson lesson in module.Lessons.OrderBy(l => l.Order))
                {
                    var blockNodes = new List<BlockNode>();
                    foreach (ContentBlock block in lesson.ContentBlocks.OrderBy(b => b.Order))
                    {
                        blockNodes.Add(ToBlockNode(block));
                        foreach (string path in UploadReferenceScanner.Scan(
                                     block.ImagesJson, block.CompareBeforeUrl, block.CompareAfterUrl))
                            mediaPaths.Add(path);
                    }

                    lessonNodes.Add(new LessonNode(
                        lesson.Slug, lesson.Title, lesson.Summary, lesson.BodyMarkdown, lesson.Order,
                        lesson.Status.ToString(), lesson.ReadingMinutes, lesson.Difficulty,
                        lesson.TranslationGroupId?.ToString(), blockNodes, lesson.Language));
                }

                nodes.Add(new ModuleNode(
                    module.Slug, module.Title, module.Summary, module.Order, module.Status.ToString(),
                    module.Language, module.TranslationGroupId?.ToString(), lessonNodes));
            }

            ModuleExport export = new(
                SchemaVersion,
                new ExportMetadata(DateTime.UtcNow, AppVersion(), SourceInstance()),
                nodes);

            byte[] zip = BuildZip(export, mediaPaths);
            string fileName = $"module-{root.Slug}.zip";

            await _audit.LogAsync("MODULE_EXPORTED", actorId,
                $"Module #{root.Id} '{root.Slug}' exporté ({modules.Count} module(s), {mediaPaths.Count} média(s) référencé(s)).");

            return ServiceResult<ModuleExportFile>.Ok("Module exporté.", new ModuleExportFile(zip, fileName));
        }

        private byte[] BuildZip(ModuleExport export, IReadOnlyCollection<string> mediaPaths)
        {
            using var ms = new MemoryStream();
            using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                ZipArchiveEntry jsonEntry = archive.CreateEntry("module.json", CompressionLevel.Optimal);
                using (Stream s = jsonEntry.Open())
                    JsonSerializer.Serialize(s, export, JsonOptions);

                foreach (string relativePath in mediaPaths)
                {
                    string fileName = Path.GetFileName(relativePath);
                    if (string.IsNullOrEmpty(fileName))
                        continue;

                    string fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, relativePath));
                    if (!File.Exists(fullPath))
                        continue; // média manquant : ignoré (warning interne non bloquant)

                    ZipArchiveEntry mediaEntry = archive.CreateEntry(
                        $"{MediaFolder}/{fileName}", CompressionLevel.Optimal);
                    using Stream dst = mediaEntry.Open();
                    using FileStream src = File.OpenRead(fullPath);
                    src.CopyTo(dst);
                }
            }

            return ms.ToArray();
        }

        private static BlockNode ToBlockNode(ContentBlock b) => new(
            Type: b.Type.ToString(),
            Order: b.Order,
            Markdown: b.Markdown,
            Code: b.Code,
            Language: b.Language,
            FileName: b.FileName,
            ImagesJson: b.ImagesJson,
            VideoProvider: b.VideoProvider?.ToString(),
            VideoUrl: b.VideoUrl,
            VideoId: b.VideoId,
            VideoTitle: b.VideoTitle,
            CalloutVariant: b.CalloutVariant,
            Heading: b.Heading,
            CompareBeforeUrl: b.CompareBeforeUrl,
            CompareAfterUrl: b.CompareAfterUrl,
            CompareBeforeLabel: b.CompareBeforeLabel,
            CompareAfterLabel: b.CompareAfterLabel,
            CompareBeforeAlt: b.CompareBeforeAlt,
            CompareAfterAlt: b.CompareAfterAlt);

        // =========================================================================================
        // PREVIEW
        // =========================================================================================

        public async Task<ServiceResult<ImportPreview>> PreviewAsync(
            string? actorRole, Stream fileStream, string fileName)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<ImportPreview>.Fail("Réservé aux modeurs.");

            ParsedArchive parsed;
            try
            {
                parsed = await ReadArchiveAsync(fileStream, fileName);
            }
            catch (TransferException ex)
            {
                return ServiceResult<ImportPreview>.Fail(ex.Message);
            }

            ModuleExport export = parsed.Export;
            bool compatible = SupportedImportVersions.Contains(export.SchemaVersion, StringComparer.Ordinal);

            var previews = export.Modules
                .Select(m => new ModulePreview(m.Slug, m.Title, m.Language ?? string.Empty, m.Lessons?.Count ?? 0))
                .ToList();

            ImportPreview preview = new(export.SchemaVersion, compatible, previews, parsed.Media.Count);
            return ServiceResult<ImportPreview>.Ok(
                compatible ? "Archive valide." : "Version de schéma incompatible.", preview);
        }

        // =========================================================================================
        // IMPORT
        // =========================================================================================

        public async Task<ServiceResult<ImportReport>> ImportAsync(
            int actorId, string? actorRole, Stream fileStream, string fileName, string mode)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<ImportReport>.Fail("Réservé aux modeurs.");

            mode = (mode ?? "upsert").Trim().ToLowerInvariant();
            if (mode != "upsert" && mode != "create")
                return ServiceResult<ImportReport>.Fail("Mode d'import invalide (upsert|create).");

            ParsedArchive parsed;
            try
            {
                parsed = await ReadArchiveAsync(fileStream, fileName);
                EnsureCompatible(parsed.Export);
                parsed = parsed with { Export = NormalizeLegacy(parsed.Export) };
                ValidatePayload(parsed.Export);
            }
            catch (TransferException ex)
            {
                return ServiceResult<ImportReport>.Fail(ex.Message);
            }

            ModuleExport export = parsed.Export;
            var warnings = new List<string>();
            var writtenMedia = new List<string>(); // chemins relatifs écrits (rollback best-effort)

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1) Médias : écriture sous le dossier de l'importeur (uploads/users/{actorId}/lesson,
                // feature 40) + table de remappage nom de fichier -> nouveau chemin servi.
                Dictionary<string, string> mediaMap = await ImportMediaAsync(parsed.Media, actorId, writtenMedia, warnings);

                // 2) Remappage des clés de traduction -> Guid.
                Dictionary<string, Guid> groupMap = await BuildTranslationGroupMapAsync(export.Modules);

                // 3) Upsert des modules.
                var results = new List<ModuleImportResult>();
                foreach (ModuleNode node in export.Modules)
                    results.Add(await UpsertModuleAsync(actorId, node, mode, mediaMap, groupMap, warnings));

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                await _audit.LogAsync("MODULE_IMPORTED", actorId,
                    $"Import de {results.Count} module(s) (mode {mode}, {writtenMedia.Count} média(s)).");

                ImportReport report = new(SchemaVersion, results, writtenMedia.Count, warnings);
                return ServiceResult<ImportReport>.Ok("Import effectué.", report);
            }
            catch (TransferException ex)
            {
                await tx.RollbackAsync();
                await DeleteMediaBestEffortAsync(writtenMedia);
                return ServiceResult<ImportReport>.Fail(ex.Message);
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                await DeleteMediaBestEffortAsync(writtenMedia);
                throw;
            }
        }

        // =========================================================================================
        // CLONAGE / TRADUCTION PAR COPIE (feature 37)
        // =========================================================================================

        public async Task<ServiceResult<string>> TranslateModuleAsync(
            int actorId, string? actorRole, int sourceModuleId, string? targetLanguage, CancellationToken ct = default)
        {
            // Charge la source (suivie : on assigne éventuellement son TranslationGroupId) avec ses
            // leçons + blocs ordonnés.
            Module? source = await _context.Modules
                .Include(m => m.Lessons)
                    .ThenInclude(l => l.ContentBlocks)
                .FirstOrDefaultAsync(m => m.Id == sourceModuleId, ct);
            if (source == null)
                return ServiceResult<string>.Fail("Module introuvable.");

            // Garde alignée sur l'ancien CreateTranslation : MODDER+ ou auteur de la source.
            if (!TutorialContent.CanContribute(actorRole) && source.AuthorId != actorId)
                return ServiceResult<string>.Fail("Action non autorisée.");

            string? language = SupportedLanguages.Canonical(targetLanguage);
            if (language == null)
                return ServiceResult<string>.Fail("Langue cible non supportée.");

            if (string.Equals(source.Language, language, StringComparison.OrdinalIgnoreCase))
                return ServiceResult<string>.Fail("La version source est déjà dans cette langue.");

            // Unicité par langue au sein du groupe : refuse si une version existe déjà dans la cible.
            if (source.TranslationGroupId is { } existingGroup &&
                await _context.Modules.AnyAsync(
                    m => m.TranslationGroupId == existingGroup && m.Language == language, ct))
                return ServiceResult<string>.Fail("Une version existe déjà dans cette langue.");

            // Groupe : créé sur la source si absent (et assigné AUSSI à la source), sinon réutilisé.
            Guid group = source.TranslationGroupId ?? Guid.NewGuid();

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
                //    nom de fichier -> nouveau chemin servi (sous le dossier de l'auteur de la copie).
                Dictionary<string, string> mediaMap = await CloneModuleMediaAsync(source, actorId, writtenMedia);

                // 2) Construit le module traduit (Draft forcé, langue cible, auteur = appelant) avec
                //    ses leçons + blocs (URLs médias réécrites via mediaMap).
                Module translation = new()
                {
                    Slug = slug,
                    Title = source.Title,
                    Summary = source.Summary,
                    Language = language,
                    Order = nextOrder + 1,
                    Status = ContentStatus.Draft, // forcé, non contournable
                    TranslationGroupId = group,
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
                    translation.Lessons.Add(
                        CloneLessonEntity(actorId, sourceLesson, lessonSlug, language, mediaMap));
                }

                _context.Modules.Add(translation);

                // Assigne le groupe à la source si elle n'en avait pas (lien bidirectionnel).
                source.TranslationGroupId = group;

                await _context.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);

                await _audit.LogAsync("MODULE_TRANSLATION_CLONED", actorId,
                    $"Module #{translation.Id} '{slug}' ({language}) cloné depuis #{source.Id} '{source.Slug}' " +
                    $"(groupe {group}, {translation.Lessons.Count} leçon(s), {writtenMedia.Count} média(s)).");

                return ServiceResult<string>.Ok("Traduction créée.", slug);
            }
            catch (TransferException ex)
            {
                await tx.RollbackAsync(ct);
                await DeleteMediaBestEffortAsync(writtenMedia);
                return ServiceResult<string>.Fail(ex.Message);
            }
            catch (Exception)
            {
                await tx.RollbackAsync(ct);
                await DeleteMediaBestEffortAsync(writtenMedia);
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
        private async Task<Dictionary<string, string>> CloneModuleMediaAsync(
            Module source, int actorId, List<string> writtenMedia)
        {
            // Remappage par NOM DE FICHIER (indépendant du schéma de chemin, hérité ou par
            // utilisateur, feature 40) : la réécriture des références retrouve un média via son nom.
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // Chemins relatifs uniques (forum/lesson, ancien ou nouveau schéma) référencés par les blocs.
            IReadOnlyCollection<string> references = UploadReferenceScanner.Scan(
                source.Lessons
                    .SelectMany(l => l.ContentBlocks)
                    .SelectMany(b => new[] { b.ImagesJson, b.CompareBeforeUrl, b.CompareAfterUrl }));

            foreach (string relativePath in references)
            {
                string fileName = Path.GetFileName(relativePath);
                string ext = Path.GetExtension(fileName).ToLowerInvariant();
                if (string.IsNullOrEmpty(fileName) || map.ContainsKey(fileName) || !AllowedMediaExtensions.Contains(ext))
                    continue;

                string fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, relativePath));
                if (!File.Exists(fullPath))
                    continue; // fichier source absent : on laisse l'URL d'origine telle quelle

                byte[] content = await File.ReadAllBytesAsync(fullPath);
                string servedPath = await CopyMediaBytesAsync(content, fileName, actorId, writtenMedia);
                map[fileName] = servedPath;
            }

            return map;
        }

        /// <summary>
        /// Clone une leçon DB en leçon neuve (brouillon, langue cible, slug régénéré, auteur =
        /// appelant) avec ses blocs ordonnés (URLs médias réécrites via <paramref name="mediaMap"/>).
        /// </summary>
        private static Lesson CloneLessonEntity(
            int actorId, Lesson source, string slug, string language, IReadOnlyDictionary<string, string> mediaMap)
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
                // Mono-langue par module (feature 37) : pas de groupe de traduction au niveau leçon.
                TranslationGroupId = null,
                AuthorId = actorId,
                CreatedAt = DateTime.UtcNow
            };

            foreach (ContentBlock block in source.ContentBlocks.OrderBy(b => b.Order))
                copy.ContentBlocks.Add(CloneBlockEntity(block, mediaMap));

            return copy;
        }

        /// <summary>
        /// Clone un <see cref="ContentBlock"/> DB en bloc neuf (sans Id/LessonId) en réécrivant les
        /// URLs médias via <paramref name="mediaMap"/> (même logique que <see cref="BuildBlock"/>
        /// côté import, mais source = entité DB plutôt que node d'export).
        /// </summary>
        private static ContentBlock CloneBlockEntity(ContentBlock b, IReadOnlyDictionary<string, string> mediaMap) => new()
        {
            Order = b.Order,
            Type = b.Type,
            Markdown = b.Markdown,
            Code = b.Code,
            Language = b.Language,
            FileName = b.FileName,
            ImagesJson = b.ImagesJson != null ? RewriteMediaUrls(b.ImagesJson, mediaMap) : null,
            VideoProvider = b.VideoProvider,
            VideoUrl = b.VideoUrl,
            VideoId = b.VideoId,
            VideoTitle = b.VideoTitle,
            CalloutVariant = b.CalloutVariant,
            Heading = b.Heading,
            CompareBeforeUrl = RewriteSingleUrl(b.CompareBeforeUrl, mediaMap),
            CompareAfterUrl = RewriteSingleUrl(b.CompareAfterUrl, mediaMap),
            CompareBeforeLabel = b.CompareBeforeLabel,
            CompareAfterLabel = b.CompareAfterLabel,
            CompareBeforeAlt = b.CompareBeforeAlt,
            CompareAfterAlt = b.CompareAfterAlt
        };

        // --- Médias ---

        private async Task<Dictionary<string, string>> ImportMediaAsync(
            IReadOnlyList<MediaEntry> media, int actorId, List<string> writtenMedia, List<string> warnings)
        {
            // Remappage par NOM DE FICHIER : la réécriture des références (ImagesJson / URLs compare)
            // retrouve un média via le nom de fichier de son chemin d'origine, quel que soit le schéma
            // embarqué dans l'archive (ancien "uploads/lesson-media/<file>" ou nouveau
            // "uploads/users/{id}/lesson/<file>", feature 40).
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (MediaEntry entry in media)
            {
                string ext = Path.GetExtension(entry.FileName).ToLowerInvariant();
                if (!AllowedMediaExtensions.Contains(ext))
                {
                    warnings.Add($"Média ignoré (extension non autorisée) : {entry.FileName}");
                    continue;
                }

                string servedPath = await CopyMediaBytesAsync(
                    entry.Content, entry.FileName, actorId, writtenMedia);

                map[entry.FileName] = servedPath;
            }

            return map;
        }

        /// <summary>
        /// Écrit un média (octets bruts) dans le dossier cible via <see cref="IFileUploadService"/>
        /// (validation magic-number réutilisée), régénère ses dérivés WebP (best-effort) et retourne
        /// le chemin SERVI (PrimaryUrl WebP pleine taille, ou repli sur l'original si la conversion a
        /// échoué / cas .gif conservé). Le chemin écrit est ajouté à <paramref name="writtenMedia"/>
        /// pour le rollback best-effort. Partagé par l'import d'archive et le clonage de traduction
        /// (feature 37). Lève <see cref="TransferException"/> si le média est rejeté à la validation.
        /// </summary>
        private async Task<string> CopyMediaBytesAsync(
            byte[] content, string fileName, int actorId, List<string> writtenMedia)
        {
            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            IFormFile form = ToFormFile(content, fileName, MimeFor(ext));

            // Cible disque = dossier leçon de l'auteur de l'import/clone (feature 40).
            string targetFolder = UserUploadPaths.For(actorId, UploadCategory.Lesson);

            string newPath;
            try
            {
                newPath = await _fileUpload.UploadAsync(
                    form, targetFolder, AllowedMediaExtensions, MaxMediaBytes);
            }
            catch (ArgumentException ex)
            {
                // Validation magic-number/MIME a rejeté le média : on échoue net l'opération.
                throw new TransferException($"Média invalide '{fileName}' : {ex.Message}");
            }

            writtenMedia.Add(newPath);

            // Régénère les dérivés WebP pour cohérence (best-effort, non bloquant). Le pipeline
            // supprime l'original brut une fois la pleine taille WebP produite : on doit donc
            // remapper les URLs vers le chemin SERVI (PrimaryUrl = WebP pleine taille, ou repli
            // sur l'original si la conversion a échoué / cas .gif/.webp conservés), jamais vers un
            // original potentiellement supprimé.
            string servedPath = newPath;
            try
            {
                ImageDerivativesResult derivatives =
                    await _imageProcessing.GenerateDerivativesAsync(newPath);
                if (!string.IsNullOrEmpty(derivatives.PrimaryUrl))
                    servedPath = derivatives.PrimaryUrl;
            }
            catch { /* dérivés optionnels : on conserve newPath comme chemin servi */ }

            return servedPath;
        }

        // Réécriture par NOM DE FICHIER (feature 40) : on retrouve chaque référence d'upload
        // embarquée (quel que soit son schéma de dossier) via le scanner, et si son nom de fichier
        // figure dans la table <nom -> chemin servi>, on substitue le chemin complet.
        private static string RewriteMediaUrls(string? value, IReadOnlyDictionary<string, string> fileNameToServed)
        {
            if (string.IsNullOrEmpty(value) || fileNameToServed.Count == 0)
                return value ?? string.Empty;

            string result = value;
            foreach (string reference in UploadReferenceScanner.Scan(value))
            {
                string fileName = Path.GetFileName(reference);
                if (fileNameToServed.TryGetValue(fileName, out string? served)
                    && !string.Equals(reference, served, StringComparison.OrdinalIgnoreCase))
                    result = result.Replace(reference, served, StringComparison.OrdinalIgnoreCase);
            }
            return result;
        }

        private static string? RewriteSingleUrl(string? url, IReadOnlyDictionary<string, string> fileNameToServed)
        {
            if (string.IsNullOrEmpty(url) || fileNameToServed.Count == 0)
                return url;

            // Ne réécrit que les références d'upload auto-hébergées ; les URLs externes https
            // (hôtes autorisés) sont laissées intactes.
            if (!url.Contains("uploads/", StringComparison.OrdinalIgnoreCase))
                return url;

            string fileName = Path.GetFileName(url.Replace('\\', '/'));
            return fileNameToServed.TryGetValue(fileName, out string? served) ? served : url;
        }

        private async Task DeleteMediaBestEffortAsync(IEnumerable<string> paths)
        {
            foreach (string p in paths)
            {
                try { await _fileUpload.DeleteWithDerivativesAsync(p); }
                catch { /* best-effort */ }
            }
        }

        // --- Remappage des groupes de traduction ---

        private async Task<Dictionary<string, Guid>> BuildTranslationGroupMapAsync(IReadOnlyList<ModuleNode> modules)
        {
            var map = new Dictionary<string, Guid>(StringComparer.Ordinal);

            foreach (ModuleNode node in modules)
            {
                if (string.IsNullOrEmpty(node.TranslationKey) || map.ContainsKey(node.TranslationKey))
                    continue;

                // Si un module en base de même slug+langue porte déjà un groupe, on le réutilise.
                Guid? existing = await _context.Modules
                    .Where(m => m.Slug == node.Slug && m.Language == node.Language && m.TranslationGroupId != null)
                    .Select(m => m.TranslationGroupId)
                    .FirstOrDefaultAsync();

                map[node.TranslationKey] = existing ?? Guid.NewGuid();
            }

            return map;
        }

        // --- Upsert module ---

        private async Task<ModuleImportResult> UpsertModuleAsync(
            int actorId, ModuleNode node, string mode,
            IReadOnlyDictionary<string, string> mediaMap,
            IReadOnlyDictionary<string, Guid> groupMap,
            List<string> warnings)
        {
            // PP-T3 : langue par défaut du module. Pour une archive 2.0 sans langue de module
            // explicite, on retombe sur la langue de la 1re leçon (cohérent avec le nouveau modèle).
            string language = node.Language
                ?? node.Lessons?.OrderBy(l => l.Order).Select(l => l.Language).FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))
                ?? SupportedLanguages.Default;
            Module? existing = await _context.Modules
                .Include(m => m.Lessons)
                    .ThenInclude(l => l.ContentBlocks)
                .FirstOrDefaultAsync(m => m.Slug == node.Slug && m.Language == language);

            Guid? groupId = node.TranslationKey != null && groupMap.TryGetValue(node.TranslationKey, out Guid g)
                ? g : (Guid?)null;

            string action;
            Module module;

            if (existing != null && mode == "upsert")
            {
                module = existing;
                action = "updated";

                module.Title = node.Title;
                module.Summary = node.Summary;
                module.Order = node.Order;
                module.Status = ParseStatus(node.Status);
                module.TranslationGroupId = groupId ?? module.TranslationGroupId;
                module.UpdatedAt = DateTime.UtcNow;

                // Remplace les leçons/blocs : suppression puis recréation (idempotent).
                _context.ContentBlocks.RemoveRange(module.Lessons.SelectMany(l => l.ContentBlocks));
                _context.Lessons.RemoveRange(module.Lessons);
                module.Lessons.Clear();
            }
            else
            {
                string slug = node.Slug;
                if (existing != null) // mode create avec conflit -> suffixe
                {
                    slug = await UniqueSlugAsync(node.Slug);
                    warnings.Add($"Slug '{node.Slug}' déjà présent : importé sous '{slug}'.");
                }

                module = new Module
                {
                    Slug = slug,
                    Title = node.Title,
                    Summary = node.Summary,
                    Order = node.Order,
                    Status = ParseStatus(node.Status),
                    Language = language,
                    TranslationGroupId = groupId,
                    AuthorId = actorId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.Modules.Add(module);
                action = "created";
            }

            int lessonCount = 0, blockCount = 0;
            foreach (LessonNode lessonNode in (node.Lessons ?? Array.Empty<LessonNode>()).OrderBy(l => l.Order))
            {
                Lesson lesson = BuildLesson(actorId, module, lessonNode, mediaMap, groupMap, warnings, out int blocks);
                module.Lessons.Add(lesson);
                lessonCount++;
                blockCount += blocks;
            }

            return new ModuleImportResult(module.Slug, action, lessonCount, blockCount);
        }

        private Lesson BuildLesson(
            int actorId, Module module, LessonNode node,
            IReadOnlyDictionary<string, string> mediaMap,
            IReadOnlyDictionary<string, Guid> groupMap,
            List<string> warnings, out int blockCount)
        {
            Guid? lessonGroup = node.TranslationKey != null && groupMap.TryGetValue(node.TranslationKey, out Guid g)
                ? g : (Guid?)null;

            Lesson lesson = new()
            {
                Slug = node.Slug,
                Title = node.Title,
                Summary = node.Summary,
                // Feature 37 (mono-langue par module) : Module.Language redevient autoritative et est
                // synchronisée sur chaque leçon. LessonNode.Language des archives 2.x reste lu pour la
                // résolution de la langue du module (cf. UpsertModuleAsync) mais n'est plus appliqué
                // tel quel à la leçon : on force la langue du module porteur.
                Language = module.Language,
                BodyMarkdown = node.BodyMarkdown ?? string.Empty,
                Order = node.Order,
                Status = ParseStatus(node.Status),
                ReadingMinutes = node.ReadingMinutes,
                Difficulty = node.Difficulty,
                TranslationGroupId = lessonGroup,
                AuthorId = actorId,
                CreatedAt = DateTime.UtcNow
            };

            blockCount = 0;
            foreach (BlockNode blockNode in (node.Blocks ?? Array.Empty<BlockNode>()).OrderBy(b => b.Order))
            {
                lesson.ContentBlocks.Add(BuildBlock(blockNode, mediaMap));
                blockCount++;
            }

            return lesson;
        }

        private static ContentBlock BuildBlock(BlockNode node, IReadOnlyDictionary<string, string> mediaMap)
        {
            ContentBlockType type = ParseBlockType(node.Type);
            return new ContentBlock
            {
                Order = node.Order,
                Type = type,
                Markdown = node.Markdown,
                Code = node.Code,
                Language = node.Language,
                FileName = node.FileName,
                ImagesJson = node.ImagesJson != null ? RewriteMediaUrls(node.ImagesJson, mediaMap) : null,
                VideoProvider = ParseVideoProvider(node.VideoProvider),
                VideoUrl = node.VideoUrl,
                VideoId = node.VideoId,
                VideoTitle = node.VideoTitle,
                CalloutVariant = node.CalloutVariant,
                Heading = node.Heading,
                CompareBeforeUrl = RewriteSingleUrl(node.CompareBeforeUrl, mediaMap),
                CompareAfterUrl = RewriteSingleUrl(node.CompareAfterUrl, mediaMap),
                CompareBeforeLabel = node.CompareBeforeLabel,
                CompareAfterLabel = node.CompareAfterLabel,
                CompareBeforeAlt = node.CompareBeforeAlt,
                CompareAfterAlt = node.CompareAfterAlt
            };
        }

        private async Task<string> UniqueSlugAsync(string baseSlug)
        {
            for (int i = 2; i < 1000; i++)
            {
                string candidate = $"{baseSlug}-{i}";
                bool taken = await _context.Modules.AnyAsync(m => m.Slug == candidate);
                if (!taken)
                    return candidate;
            }
            return $"{baseSlug}-{Guid.NewGuid():N}".Substring(0, 80);
        }

        // =========================================================================================
        // Lecture & validation de l'archive
        // =========================================================================================

        private async Task<ParsedArchive> ReadArchiveAsync(Stream fileStream, string fileName)
        {
            bool isJson = fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

            // Bufferise pour permettre une lecture aléatoire (ZipArchive) et borner la taille.
            using var buffer = new MemoryStream();
            await fileStream.CopyToAsync(buffer);
            buffer.Position = 0;

            if (isJson)
            {
                if (buffer.Length > MaxJsonBytes)
                    throw new TransferException("Fichier JSON trop volumineux.");
                ModuleExport export = DeserializeJson(buffer.ToArray());
                return new ParsedArchive(export, Array.Empty<MediaEntry>());
            }

            return ReadZip(buffer);
        }

        private ParsedArchive ReadZip(MemoryStream buffer)
        {
            ModuleExport? export = null;
            var media = new List<MediaEntry>();

            using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);

            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                string name = entry.FullName.Replace('\\', '/');

                // Anti path-traversal : pas de chemin absolu ni de "..".
                if (Path.IsPathRooted(name) || name.Contains("..", StringComparison.Ordinal))
                    throw new TransferException($"Entrée d'archive non sécurisée : {entry.FullName}");

                if (string.Equals(name, "module.json", StringComparison.OrdinalIgnoreCase))
                {
                    if (entry.Length > MaxJsonBytes)
                        throw new TransferException("module.json trop volumineux.");
                    using Stream s = entry.Open();
                    using var ms = new MemoryStream();
                    s.CopyTo(ms);
                    export = DeserializeJson(ms.ToArray());
                }
                else if (name.StartsWith($"{MediaFolder}/", StringComparison.OrdinalIgnoreCase))
                {
                    string mediaFile = Path.GetFileName(name);
                    if (string.IsNullOrEmpty(mediaFile))
                        continue; // entrée de dossier
                    if (media.Count >= MaxMediaEntries)
                        throw new TransferException("Trop de médias dans l'archive.");
                    if (entry.Length > MaxMediaBytes)
                        throw new TransferException($"Média trop volumineux : {mediaFile}");

                    using Stream s = entry.Open();
                    using var ms = new MemoryStream();
                    s.CopyTo(ms);
                    media.Add(new MediaEntry(mediaFile, ms.ToArray()));
                }
                // toute autre entrée est ignorée
            }

            if (export == null)
                throw new TransferException("Archive invalide : module.json manquant.");

            return new ParsedArchive(export, media);
        }

        private static ModuleExport DeserializeJson(byte[] bytes)
        {
            try
            {
                ModuleExport? export = JsonSerializer.Deserialize<ModuleExport>(bytes, JsonOptions);
                if (export == null)
                    throw new TransferException("module.json vide ou illisible.");
                if (string.IsNullOrWhiteSpace(export.SchemaVersion))
                    throw new TransferException("schemaVersion manquant.");
                // La compatibilité de version n'est PAS vérifiée ici : la prévisualisation doit
                // pouvoir la rapporter (Compatible=false) sans échouer ; l'import la rejette via
                // EnsureCompatible avant toute persistance.
                if (export.Modules == null || export.Modules.Count == 0)
                    throw new TransferException("Aucun module dans l'archive.");
                return export;
            }
            catch (JsonException ex)
            {
                throw new TransferException($"JSON invalide : {ex.Message}");
            }
        }

        /// <summary>Refuse net une version de schéma non supportée (avant toute persistance).</summary>
        private static void EnsureCompatible(ModuleExport export)
        {
            if (!SupportedImportVersions.Contains(export.SchemaVersion, StringComparer.Ordinal))
                throw new TransferException(
                    $"Version de schéma incompatible : '{export.SchemaVersion}' " +
                    $"(supportées : {string.Join(", ", SupportedImportVersions)}).");
        }

        /// <summary>
        /// Rétro-compat PP-T3 : pour une archive 1.x (langue au niveau module), propage la langue du
        /// module à chaque mini-cours qui n'en porte pas, et renvoie un export normalisé. Après cet
        /// appel, chaque LessonNode a une <c>Language</c> renseignée (validée par <see cref="ValidatePayload"/>).
        /// Les archives 2.0 sont renvoyées telles quelles.
        /// </summary>
        private static ModuleExport NormalizeLegacy(ModuleExport export)
        {
            if (!string.Equals(export.SchemaVersion, LegacyLanguageSchemaVersion, StringComparison.Ordinal))
                return export;

            var modules = export.Modules
                .Select(m =>
                {
                    string moduleLang = m.Language ?? string.Empty;
                    var lessons = (m.Lessons ?? Array.Empty<LessonNode>())
                        .Select(l => string.IsNullOrWhiteSpace(l.Language) ? l with { Language = moduleLang } : l)
                        .ToList();
                    return m with { Lessons = lessons };
                })
                .ToList();

            return export with { Modules = modules };
        }

        /// <summary>Validation stricte des bornes et enums (anti contenu hostile).</summary>
        private static void ValidatePayload(ModuleExport export)
        {
            if (export.Modules.Count > MaxModules)
                throw new TransferException($"Trop de modules ({export.Modules.Count} > {MaxModules}).");

            foreach (ModuleNode m in export.Modules)
            {
                if (string.IsNullOrWhiteSpace(m.Slug))
                    throw new TransferException("Module sans slug.");
                Require(m.Title, TutorialContent.ModuleTitleMaxLength, $"Titre de module '{m.Slug}'");
                MaxLen(m.Summary, TutorialContent.ModuleSummaryMaxLength, $"Résumé de module '{m.Slug}'");
                // PP-T3 : langue du module optionnelle (défaut de pré-remplissage), bornée si présente.
                MaxLen(m.Language, 10, $"Langue de module '{m.Slug}'");
                MaxLen(m.Slug, 80, $"Slug de module '{m.Slug}'");
                _ = ParseStatus(m.Status);

                var lessons = m.Lessons ?? Array.Empty<LessonNode>();
                if (lessons.Count > MaxLessonsPerModule)
                    throw new TransferException($"Module '{m.Slug}' : trop de leçons ({lessons.Count}).");

                foreach (LessonNode l in lessons)
                {
                    if (string.IsNullOrWhiteSpace(l.Slug))
                        throw new TransferException($"Module '{m.Slug}' : leçon sans slug.");
                    Require(l.Title, TutorialContent.LessonTitleMaxLength, $"Titre de leçon '{l.Slug}'");
                    MaxLen(l.Summary, TutorialContent.LessonSummaryMaxLength, $"Résumé de leçon '{l.Slug}'");
                    MaxLen(l.Slug, 90, $"Slug de leçon '{l.Slug}'");
                    // PP-T3 : langue du mini-cours requise (après normalisation des archives 1.x).
                    Require(l.Language, 10, $"Langue de leçon '{l.Slug}'");
                    MaxLen(l.BodyMarkdown, TutorialContent.BodyMaxLength, $"Corps de leçon '{l.Slug}'");
                    _ = ParseStatus(l.Status);
                    if (l.Difficulty is { } d && (d < TutorialContent.MinDifficulty || d > TutorialContent.MaxDifficulty))
                        throw new TransferException($"Leçon '{l.Slug}' : difficulté hors bornes.");

                    var blocks = l.Blocks ?? Array.Empty<BlockNode>();
                    if (blocks.Count > TutorialContent.MaxBlocksPerLesson)
                        throw new TransferException($"Leçon '{l.Slug}' : trop de blocs ({blocks.Count}).");

                    foreach (BlockNode b in blocks)
                    {
                        _ = ParseBlockType(b.Type); // rejette un type inconnu
                        _ = ParseVideoProvider(b.VideoProvider);
                        MaxLen(b.Language, 30, $"Langage de bloc (leçon '{l.Slug}')");
                        MaxLen(b.FileName, 200, $"Nom de fichier de bloc (leçon '{l.Slug}')");
                        MaxLen(b.VideoUrl, 500, $"VideoUrl de bloc (leçon '{l.Slug}')");
                        MaxLen(b.VideoId, 64, $"VideoId de bloc (leçon '{l.Slug}')");
                        MaxLen(b.VideoTitle, 200, $"VideoTitle de bloc (leçon '{l.Slug}')");
                        MaxLen(b.CalloutVariant, 40, $"CalloutVariant de bloc (leçon '{l.Slug}')");
                        MaxLen(b.Heading, 200, $"Heading de bloc (leçon '{l.Slug}')");
                        MaxLen(b.CompareBeforeUrl, 500, $"CompareBeforeUrl (leçon '{l.Slug}')");
                        MaxLen(b.CompareAfterUrl, 500, $"CompareAfterUrl (leçon '{l.Slug}')");
                        MaxLen(b.CompareBeforeLabel, TutorialContent.CompareLabelMaxLength, $"CompareBeforeLabel (leçon '{l.Slug}')");
                        MaxLen(b.CompareAfterLabel, TutorialContent.CompareLabelMaxLength, $"CompareAfterLabel (leçon '{l.Slug}')");
                        MaxLen(b.CompareBeforeAlt, TutorialContent.MediaAltMaxLength, $"CompareBeforeAlt (leçon '{l.Slug}')");
                        MaxLen(b.CompareAfterAlt, TutorialContent.MediaAltMaxLength, $"CompareAfterAlt (leçon '{l.Slug}')");
                    }
                }
            }
        }

        private static void Require(string? value, int max, string label)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new TransferException($"{label} : valeur requise.");
            MaxLen(value, max, label);
        }

        private static void MaxLen(string? value, int max, string label)
        {
            if (value != null && value.Length > max)
                throw new TransferException($"{label} : dépasse {max} caractères.");
        }

        // --- Parsing d'enums (refus net si invalide) ---

        private static ContentStatus ParseStatus(string? value) =>
            Enum.TryParse(value, ignoreCase: true, out ContentStatus s)
                ? s
                : throw new TransferException($"Statut inconnu : '{value}'.");

        private static ContentBlockType ParseBlockType(string? value) =>
            Enum.TryParse(value, ignoreCase: true, out ContentBlockType t)
                ? t
                : throw new TransferException($"Type de bloc inconnu : '{value}'.");

        private static VideoProvider? ParseVideoProvider(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return null;
            return Enum.TryParse(value, ignoreCase: true, out VideoProvider p)
                ? p
                : throw new TransferException($"Fournisseur vidéo inconnu : '{value}'.");
        }

        // --- Helpers divers ---

        private static IFormFile ToFormFile(byte[] content, string fileName, string contentType)
        {
            var ms = new MemoryStream(content);
            return new FormFile(ms, 0, content.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }

        private static string MimeFor(string ext) => ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "application/octet-stream"
        };

        private static string? AppVersion() =>
            typeof(ModuleTransferService).Assembly.GetName().Version?.ToString();

        private static string? SourceInstance() =>
            Environment.GetEnvironmentVariable("INSTANCE_NAME") ?? Environment.MachineName;

        // --- Types internes ---

        private sealed record ParsedArchive(ModuleExport Export, IReadOnlyList<MediaEntry> Media);
        private sealed record MediaEntry(string FileName, byte[] Content);

        /// <summary>Erreur métier d'import (message destiné au client, mappé en 400).</summary>
        private sealed class TransferException : Exception
        {
            public TransferException(string message) : base(message) { }
        }
    }
}
