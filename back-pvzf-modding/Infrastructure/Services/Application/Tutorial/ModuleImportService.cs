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
    /// - Un import n'approprie jamais le contenu d'autrui : il suit les règles de l'éditeur. Un
    ///   mini-cours existant (visible de l'importeur, même slug) est révisé EN PLACE (même Id, auteur
    ///   inchangé, version archivée, LESSON_UPDATED) ; un nouveau mini-cours a l'importeur pour
    ///   auteur ; un mini-cours absent de l'archive n'est supprimé que par un ADMIN+ (LESSON_DELETED),
    ///   sinon il est conservé et signalé. Les blocs passent la validation de l'éditeur.
    /// </summary>
    public class ModuleImportService : IModuleImportService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogger _audit;
        private readonly ILessonVersioningService _versioning;
        private readonly ModuleMediaTransfer _media;

        public ModuleImportService(
            AppDbContext context,
            IFileUploadService fileUpload,
            IImageProcessingService imageProcessing,
            ILessonVersioningService versioning,
            IAuditLogger audit)
        {
            _context = context;
            _audit = audit;
            _versioning = versioning;
            _media = new ModuleMediaTransfer(fileUpload, imageProcessing);
        }

        /// <summary>Entrée d'audit différée après commit (les Id des créations ne sont connus qu'alors).</summary>
        private sealed record PendingAudit(string Action, Func<string> Details);

        /// <summary>Contenu d'un mini-cours importé, validé par les règles de l'éditeur.</summary>
        private sealed record ValidatedLesson(
            string Title, string? Summary, List<ContentBlock> Blocks, string BodyText, ContentStatus Status);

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
            var audits = new List<PendingAudit>();

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1) Médias : écriture sous le dossier de l'importeur (uploads/users/{actorId}/lesson,
                // feature 40) + table de remappage nom de fichier -> nouveau chemin servi.
                Dictionary<string, string> mediaMap = await ImportMediaAsync(parsed.Media, actorId, writtenMedia, warnings);

                // 2) Upsert des modules.
                var results = new List<ModuleImportResult>();
                var claimed = new ClaimedSlugs();
                foreach (ModuleNode node in export.Modules)
                    results.Add(await UpsertModuleAsync(
                        ContentViewer.Of(actorId, actorRole), actorId, actorRole, node, mode, mediaMap, claimed, warnings, audits));

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                foreach (PendingAudit entry in audits)
                    await _audit.LogAsync(entry.Action, actorId, entry.Details());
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

        /// <summary>
        /// Slugs attribués par l'import en cours, pas encore en base (un seul SaveChanges final) :
        /// les index uniques (IX_Modules_Slug, IX_Lessons_Slug) portent sur le slug seul, toutes
        /// langues confondues, et se jugent donc sur la base ET sur ce qui précède dans l'archive.
        /// </summary>
        private sealed class ClaimedSlugs
        {
            public HashSet<string> Modules { get; } = new(StringComparer.Ordinal);
            public HashSet<string> Lessons { get; } = new(StringComparer.Ordinal);
        }

        private async Task<ModuleImportResult> UpsertModuleAsync(
            ContentViewer viewer, int actorId, string? actorRole, ModuleNode node, string mode,
            IReadOnlyDictionary<string, string> mediaMap,
            ClaimedSlugs claimed,
            List<string> warnings, List<PendingAudit> audits)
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
            // Slug déjà attribué par un module précédent de l'archive : jamais un second upsert.
            bool claimedHere = claimed.Modules.Contains(node.Slug);
            // Unicité du slug toutes langues confondues : un slug pris dans une autre langue
            // est aussi un conflit (création suffixée), pas une identité.
            bool slugTaken = existing != null || claimedHere
                || await _context.Modules.AnyAsync(m => m.Slug == node.Slug);

            string action;
            Module module;
            ContentStatus moduleStatus = ModuleArchiveCodec.ParseStatus(node.Status);
            // Mini-cours révisables en place : ceux du module que l'importeur voit (comme dans
            // l'éditeur). Les brouillons d'un tiers portés par ce module restent hors de portée.
            Dictionary<string, Lesson> revisable = new(StringComparer.Ordinal);

            if (existing != null && mode == "upsert" && !claimedHere)
            {
                module = existing;
                action = "updated";
                bool justPublished = moduleStatus == ContentStatus.Published && module.Status != ContentStatus.Published;

                // Mêmes champs que l'édition d'un module ; l'auteur du module est inchangé.
                module.Title = node.Title;
                module.Summary = node.Summary;
                module.Order = node.Order;
                module.Status = moduleStatus;
                module.UpdatedAt = DateTime.UtcNow;
                audits.Add(new("MODULE_UPDATED", () => $"Module #{module.Id} '{module.Slug}' mis à jour par import."));
                if (justPublished)
                    audits.Add(new("MODULE_PUBLISHED", () => $"Module #{module.Id} '{module.Slug}' publié par import."));

                int[] visibleIds = await _context.Lessons
                    .Where(l => l.ModuleId == module.Id)
                    .Where(ContentVisibility.Lessons(viewer))
                    .Select(l => l.Id)
                    .ToArrayAsync();
                foreach (Lesson lesson in module.Lessons.Where(l => visibleIds.Contains(l.Id)))
                    revisable[lesson.Slug] = lesson;
            }
            else
            {
                string slug = node.Slug;
                if (slugTaken) // mode create avec conflit, ou module d'un tiers invisible -> suffixe
                {
                    slug = await UniqueSlugAsync(node.Slug, claimed.Modules);
                    warnings.Add($"Slug '{node.Slug}' déjà présent : importé sous '{slug}'.");
                }

                module = new Module
                {
                    Slug = slug,
                    Title = node.Title,
                    Summary = node.Summary,
                    Order = node.Order,
                    Status = moduleStatus,
                    Language = language,
                    AuthorId = actorId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.Modules.Add(module);
                action = "created";
                audits.Add(new("MODULE_CREATED", () => $"Module #{module.Id} '{module.Slug}' créé par import."));
                if (moduleStatus == ContentStatus.Published)
                    audits.Add(new("MODULE_PUBLISHED", () => $"Module #{module.Id} '{module.Slug}' publié par import."));
            }
            claimed.Modules.Add(module.Slug);

            // Slugs de mini-cours déjà pris hors des mini-cours révisables (brouillons d'un tiers,
            // autres modules) : la leçon entrante est suffixée plutôt que de violer l'unicité.
            LessonNode[] lessonNodes = (node.Lessons ?? Array.Empty<LessonNode>()).OrderBy(l => l.Order).ToArray();
            string[] incomingSlugs = lessonNodes.Select(l => l.Slug).ToArray();
            int[] revisableIds = revisable.Values.Select(l => l.Id).ToArray();
            HashSet<string> reservedSlugs = (await _context.Lessons
                .Where(l => incomingSlugs.Contains(l.Slug) && !revisableIds.Contains(l.Id))
                .Select(l => l.Slug)
                .ToListAsync()).ToHashSet(StringComparer.Ordinal);
            reservedSlugs.UnionWith(claimed.Lessons);

            int lessonCount = 0, blockCount = 0;
            foreach (LessonNode original in lessonNodes)
            {
                ValidatedLesson content = Validate(original, mediaMap);
                string keptSlug;
                if (revisable.Remove(original.Slug, out Lesson? current))
                {
                    await ReviseLessonAsync(current, module, original, content, actorId, audits);
                    keptSlug = current.Slug;
                }
                else
                {
                    LessonNode lessonNode = original;
                    if (reservedSlugs.Contains(original.Slug))
                    {
                        lessonNode = original with { Slug = await UniqueLessonSlugAsync(original.Slug, reservedSlugs) };
                        warnings.Add($"Slug de mini-cours '{original.Slug}' déjà présent : importé sous '{lessonNode.Slug}'.");
                    }
                    keptSlug = lessonNode.Slug;

                    Lesson lesson = BuildLesson(actorId, module, lessonNode, content);
                    module.Lessons.Add(lesson);
                    audits.Add(new("LESSON_CREATED", () => $"Lesson #{lesson.Id} '{lesson.Slug}' créée par import."));
                    if (lesson.Status == ContentStatus.Published)
                        audits.Add(new("LESSON_PUBLISHED", () => $"Lesson #{lesson.Id} '{lesson.Slug}' publiée par import."));
                }

                // Slug d'origine et slug retenu : ni un doublon plus loin dans l'archive ni un second
                // suffixe identique (rien n'est encore en base) ne peuvent plus le reprendre.
                reservedSlugs.Add(original.Slug);
                reservedSlugs.Add(keptSlug);
                claimed.Lessons.Add(keptSlug);
                lessonCount++;
                blockCount += content.Blocks.Count;
            }

            // Mini-cours visibles absents de l'archive : la suppression reste réservée aux ADMIN+,
            // comme dans l'éditeur ; pour un contributeur, ils sont conservés et signalés.
            foreach (Lesson orphan in revisable.Values)
            {
                if (!TutorialContent.CanDelete(actorRole))
                {
                    warnings.Add($"Mini-cours '{orphan.Slug}' absent de l'archive : conservé (suppression réservée aux administrateurs).");
                    continue;
                }

                int orphanId = orphan.Id;
                string orphanSlug = orphan.Slug;
                _context.ContentBlocks.RemoveRange(orphan.ContentBlocks);
                _context.Lessons.Remove(orphan);
                module.Lessons.Remove(orphan);
                audits.Add(new("LESSON_DELETED", () => $"Lesson #{orphanId} '{orphanSlug}' supprimée (absente de l'archive importée)."));
            }

            return new ModuleImportResult(module.Slug, action, lessonCount, blockCount);
        }

        /// <summary>
        /// Révision en place d'un mini-cours existant, comme l'éditeur : état courant archivé dans
        /// l'historique des versions, puis contenu remplacé. Id, slug et auteur sont conservés.
        /// </summary>
        private async Task ReviseLessonAsync(
            Lesson lesson, Module module, LessonNode node, ValidatedLesson content, int actorId, List<PendingAudit> audits)
        {
            bool justPublished = content.Status == ContentStatus.Published && lesson.Status != ContentStatus.Published;

            await _versioning.SnapshotLesson(lesson, actorId);

            lesson.Title = content.Title;
            lesson.Summary = content.Summary;
            lesson.Language = module.Language;
            lesson.Order = node.Order;
            lesson.Difficulty = node.Difficulty;
            lesson.Status = content.Status;
            _context.ContentBlocks.RemoveRange(lesson.ContentBlocks);
            lesson.ContentBlocks = content.Blocks;
            lesson.BodyMarkdown = content.BodyText;
            lesson.ReadingMinutes = TutorialContent.EstimateReadingMinutes(content.BodyText);
            lesson.UpdatedAt = DateTime.UtcNow;

            audits.Add(new("LESSON_UPDATED", () => $"Lesson #{lesson.Id} '{lesson.Slug}' mise à jour par import."));
            if (justPublished)
                audits.Add(new("LESSON_PUBLISHED", () => $"Lesson #{lesson.Id} '{lesson.Slug}' publiée par import."));
        }

        private static Lesson BuildLesson(int actorId, Module module, LessonNode node, ValidatedLesson content) => new()
        {
            Slug = node.Slug,
            Title = content.Title,
            Summary = content.Summary,
            // Un module = une langue : la langue de chaque leçon est forcée sur celle du module porteur.
            Language = module.Language,
            BodyMarkdown = content.BodyText,
            Order = node.Order,
            Status = content.Status,
            ReadingMinutes = TutorialContent.EstimateReadingMinutes(content.BodyText),
            Difficulty = node.Difficulty,
            AuthorId = actorId,
            CreatedAt = DateTime.UtcNow,
            ContentBlocks = content.Blocks
        };

        /// <summary>
        /// Applique aux blocs du mini-cours importé, après remappage des médias, les règles de
        /// l'éditeur (hôtes de médias, fournisseurs vidéo, langages, variantes, bornes). Une violation
        /// fait échouer tout l'import (transaction annulée). Titre, résumé et corps gardent les bornes
        /// de l'archive (ValidatePayload) ; un mini-cours sans bloc (contenu hérité, corps seul) est
        /// importé tel quel.
        /// </summary>
        private static ValidatedLesson Validate(LessonNode node, IReadOnlyDictionary<string, string> mediaMap)
        {
            ContentStatus status = ModuleArchiveCodec.ParseStatus(node.Status);
            if (node.Blocks is not { Count: > 0 } blocks)
                return new ValidatedLesson(node.Title, node.Summary, [], node.BodyMarkdown ?? string.Empty, status);

            List<ContentBlockInput> inputs = blocks
                .OrderBy(b => b.Order)
                .Select(b => ToInput(BuildBlock(b, mediaMap)))
                .ToList();
            string? error = LessonBlockBuilder.BuildBlocks(
                inputs, legacyBody: null, out List<ContentBlock> built, out string bodyText);
            if (error != null)
                throw new TransferException($"Mini-cours '{node.Slug}' : {error}");

            return new ValidatedLesson(node.Title, node.Summary, built, bodyText, status);
        }

        private static ContentBlockInput ToInput(ContentBlock block)
        {
            ContentBlockDto dto = LessonBlockBuilder.ToBlockDto(block);
            return new ContentBlockInput(
                0, dto.Order, dto.Type, dto.Markdown, dto.Code, dto.Language, dto.FileName,
                dto.VideoProvider, dto.VideoUrl, dto.VideoTitle, dto.CalloutVariant, dto.Heading,
                dto.Images, dto.Compare);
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

        private const int ModuleSlugMaxLength = 80;
        private const int LessonSlugMaxLength = 90;

        private async Task<string> UniqueSlugAsync(string baseSlug, IReadOnlySet<string> claimed)
        {
            for (int i = 2; i < 1000; i++)
            {
                string candidate = Suffixed(baseSlug, i.ToString(), ModuleSlugMaxLength);
                if (!claimed.Contains(candidate) && !await _context.Modules.AnyAsync(m => m.Slug == candidate))
                    return candidate;
            }
            return Suffixed(baseSlug, Guid.NewGuid().ToString("N"), ModuleSlugMaxLength);
        }

        private async Task<string> UniqueLessonSlugAsync(string baseSlug, IReadOnlySet<string> reserved)
        {
            for (int i = 2; i < 1000; i++)
            {
                string candidate = Suffixed(baseSlug, i.ToString(), LessonSlugMaxLength);
                if (!reserved.Contains(candidate) && !await _context.Lessons.AnyAsync(l => l.Slug == candidate))
                    return candidate;
            }
            return Suffixed(baseSlug, Guid.NewGuid().ToString("N"), LessonSlugMaxLength);
        }

        /// <summary>
        /// <c>{base}-{suffix}</c> borné à la longueur de la colonne : la base est tronquée, jamais
        /// le suffixe (un slug de longueur maximale reste suffixable sans dépassement).
        /// </summary>
        private static string Suffixed(string baseSlug, string suffix, int maxLength)
        {
            int room = maxLength - suffix.Length - 1;
            string head = baseSlug.Length > room ? baseSlug[..room].TrimEnd('-') : baseSlug;
            return $"{head}-{suffix}";
        }
    }
}
