using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Implémentation de la prévisualisation et de l'import transactionnel d'une archive de module.
    ///
    /// Décisions clés :
    /// - À l'import : écriture des médias via <see cref="IFileUploadService"/> (validation magic
    ///   number réutilisée), table de remappage ancien→nouveau chemin, réécriture des URLs.
    /// - Tout l'import dans une transaction EF ; rollback complet + suppression best-effort des
    ///   médias écrits en cas d'échec.
    /// </summary>
    public class ModuleImportService : IModuleImportService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogger _audit;
        private readonly ModuleMediaTransfer _media;

        public ModuleImportService(
            AppDbContext context,
            IFileUploadService fileUpload,
            IImageProcessingService imageProcessing,
            IAuditLogger audit)
        {
            _context = context;
            _audit = audit;
            _media = new ModuleMediaTransfer(fileUpload, imageProcessing);
        }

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
                parsed = await ModuleArchiveCodec.ReadArchiveAsync(fileStream, fileName);
            }
            catch (TransferException ex)
            {
                return ServiceResult<ImportPreview>.Fail(ex.Message);
            }

            ModuleExport export = parsed.Export;
            bool compatible = ModuleArchiveCodec.SupportedImportVersions
                .Contains(export.SchemaVersion, StringComparer.Ordinal);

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
                parsed = await ModuleArchiveCodec.ReadArchiveAsync(fileStream, fileName);
                ModuleArchiveCodec.EnsureCompatible(parsed.Export);
                parsed = parsed with { Export = ModuleArchiveCodec.NormalizeLegacy(parsed.Export) };
                ModuleArchiveCodec.ValidatePayload(parsed.Export);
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

                // 2) Upsert des modules.
                var results = new List<ModuleImportResult>();
                foreach (ModuleNode node in export.Modules)
                    results.Add(await UpsertModuleAsync(
                        ContentViewer.Of(actorId, actorRole), actorId, node, mode, mediaMap, warnings));

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                await _audit.LogAsync("MODULE_IMPORTED", actorId,
                    $"Import de {results.Count} module(s) (mode {mode}, {writtenMedia.Count} média(s)).");

                ImportReport report = new(ModuleArchiveCodec.SchemaVersion, results, writtenMedia.Count, warnings);
                return ServiceResult<ImportReport>.Ok("Import effectué.", report);
            }
            catch (TransferException ex)
            {
                await tx.RollbackAsync();
                await _media.DeleteMediaBestEffortAsync(writtenMedia);
                return ServiceResult<ImportReport>.Fail(ex.Message);
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                await _media.DeleteMediaBestEffortAsync(writtenMedia);
                throw;
            }
        }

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
                if (!ModuleArchiveCodec.AllowedMediaExtensions.Contains(ext))
                {
                    warnings.Add($"Média ignoré (extension non autorisée) : {entry.FileName}");
                    continue;
                }

                string servedPath = await _media.CopyMediaBytesAsync(
                    entry.Content, entry.FileName, actorId, writtenMedia);

                map[entry.FileName] = servedPath;
            }

            return map;
        }

        // --- Upsert module ---

        private async Task<ModuleImportResult> UpsertModuleAsync(
            ContentViewer viewer, int actorId, ModuleNode node, string mode,
            IReadOnlyDictionary<string, string> mediaMap,
            List<string> warnings)
        {
            // PP-T3 : langue par défaut du module. Pour une archive 2.0 sans langue de module
            // explicite, on retombe sur la langue de la 1re leçon (cohérent avec le nouveau modèle).
            string language = node.Language
                ?? node.Lessons?.OrderBy(l => l.Order).Select(l => l.Language).FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))
                ?? SupportedLanguages.Default;
            // Upsert borné par la règle de visibilité : le brouillon d'un tiers n'est jamais écrasé.
            // Son slug reste pris : l'archive est alors importée comme une création suffixée.
            // AsSplitQuery : leçons puis blocs (deux collections imbriquées) ; en requête unique,
            // chaque bloc dupliquerait les colonnes du module et de sa leçon (avertissement EF 20504).
            Module? existing = await _context.Modules
                .AsSplitQuery()
                .Include(m => m.Lessons)
                    .ThenInclude(l => l.ContentBlocks)
                .Where(ContentVisibility.Modules(viewer))
                .FirstOrDefaultAsync(m => m.Slug == node.Slug && m.Language == language);
            bool slugTaken = existing != null || await _context.Modules
                .AnyAsync(m => m.Slug == node.Slug && m.Language == language);

            string action;
            Module module;
            int[] replacedIds = Array.Empty<int>();

            if (existing != null && mode == "upsert")
            {
                module = existing;
                action = "updated";

                module.Title = node.Title;
                module.Summary = node.Summary;
                module.Order = node.Order;
                module.Status = ModuleArchiveCodec.ParseStatus(node.Status);
                module.UpdatedAt = DateTime.UtcNow;

                // Remplace les leçons/blocs visibles de l'importeur : suppression puis recréation
                // (idempotent). Les brouillons d'un tiers portés par ce module sont conservés.
                replacedIds = await _context.Lessons
                    .Where(l => l.ModuleId == module.Id)
                    .Where(ContentVisibility.Lessons(viewer))
                    .Select(l => l.Id)
                    .ToArrayAsync();
                List<Lesson> replaced = module.Lessons.Where(l => replacedIds.Contains(l.Id)).ToList();
                _context.ContentBlocks.RemoveRange(replaced.SelectMany(l => l.ContentBlocks));
                _context.Lessons.RemoveRange(replaced);
                foreach (Lesson lesson in replaced)
                    module.Lessons.Remove(lesson);
            }
            else
            {
                string slug = node.Slug;
                if (slugTaken) // mode create avec conflit, ou module d'un tiers invisible -> suffixe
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
                    Status = ModuleArchiveCodec.ParseStatus(node.Status),
                    Language = language,
                    AuthorId = actorId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.Modules.Add(module);
                action = "created";
            }

            // Slugs de mini-cours déjà pris hors des leçons remplacées (brouillons d'un tiers conservés,
            // autres modules) : la leçon entrante est suffixée plutôt que de violer l'unicité.
            LessonNode[] lessonNodes = (node.Lessons ?? Array.Empty<LessonNode>()).OrderBy(l => l.Order).ToArray();
            string[] incomingSlugs = lessonNodes.Select(l => l.Slug).ToArray();
            HashSet<string> reservedSlugs = (await _context.Lessons
                .Where(l => incomingSlugs.Contains(l.Slug) && !replacedIds.Contains(l.Id))
                .Select(l => l.Slug)
                .ToListAsync()).ToHashSet(StringComparer.Ordinal);

            int lessonCount = 0, blockCount = 0;
            foreach (LessonNode original in lessonNodes)
            {
                LessonNode lessonNode = original;
                if (reservedSlugs.Contains(original.Slug))
                {
                    lessonNode = original with { Slug = await UniqueLessonSlugAsync(original.Slug, reservedSlugs) };
                    warnings.Add($"Slug de mini-cours '{original.Slug}' déjà présent : importé sous '{lessonNode.Slug}'.");
                }
                reservedSlugs.Add(lessonNode.Slug);

                Lesson lesson = BuildLesson(actorId, module, lessonNode, mediaMap, out int blocks);
                module.Lessons.Add(lesson);
                lessonCount++;
                blockCount += blocks;
            }

            return new ModuleImportResult(module.Slug, action, lessonCount, blockCount);
        }

        private Lesson BuildLesson(
            int actorId, Module module, LessonNode node,
            IReadOnlyDictionary<string, string> mediaMap,
            out int blockCount)
        {
            Lesson lesson = new()
            {
                Slug = node.Slug,
                Title = node.Title,
                Summary = node.Summary,
                // Un module = une langue : la langue de chaque leçon est forcée sur celle du module porteur.
                Language = module.Language,
                BodyMarkdown = node.BodyMarkdown ?? string.Empty,
                Order = node.Order,
                Status = ModuleArchiveCodec.ParseStatus(node.Status),
                ReadingMinutes = node.ReadingMinutes,
                Difficulty = node.Difficulty,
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
            ContentBlockType type = ModuleArchiveCodec.ParseBlockType(node.Type);
            return new ContentBlock
            {
                Order = node.Order,
                Type = type,
                Markdown = node.Markdown,
                Code = node.Code,
                Language = node.Language,
                FileName = node.FileName,
                ImagesJson = node.ImagesJson != null ? ModuleMediaTransfer.RewriteMediaUrls(node.ImagesJson, mediaMap) : null,
                VideoProvider = ModuleArchiveCodec.ParseVideoProvider(node.VideoProvider),
                VideoUrl = node.VideoUrl,
                VideoId = node.VideoId,
                VideoTitle = node.VideoTitle,
                CalloutVariant = node.CalloutVariant,
                Heading = node.Heading,
                CompareBeforeUrl = ModuleMediaTransfer.RewriteSingleUrl(node.CompareBeforeUrl, mediaMap),
                CompareAfterUrl = ModuleMediaTransfer.RewriteSingleUrl(node.CompareAfterUrl, mediaMap),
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

        private async Task<string> UniqueLessonSlugAsync(string baseSlug, IReadOnlySet<string> reserved)
        {
            for (int i = 2; i < 1000; i++)
            {
                string candidate = $"{baseSlug}-{i}";
                if (!reserved.Contains(candidate) && !await _context.Lessons.AnyAsync(l => l.Slug == candidate))
                    return candidate;
            }
            string fallback = $"{baseSlug}-{Guid.NewGuid():N}";
            return fallback.Length > 80 ? fallback[..80] : fallback;
        }
    }
}
