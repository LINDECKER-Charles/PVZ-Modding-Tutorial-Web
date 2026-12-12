using System.IO.Compression;
using System.Text.Json;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Implémentation de l'export d'un module en archive ZIP : <c>module.json</c> (indenté,
    /// camelCase) + <c>media/&lt;guid.ext&gt;</c>. Médias collectés via
    /// <see cref="UploadReferenceScanner"/> sur ImagesJson + Compare*Url ; les fichiers manquants
    /// sur disque sont ignorés (non bloquant).
    /// </summary>
    public class ModuleExportService : IModuleExportService
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditLogger _audit;

        public ModuleExportService(AppDbContext context, IWebHostEnvironment env, IAuditLogger audit)
        {
            _context = context;
            _env = env;
            _audit = audit;
        }

        public async Task<ServiceResult<ModuleExportFile>> ExportAsync(
            int actorId, string? actorRole, int moduleId)
        {
            if (!TutorialContent.CanContribute(actorRole))
                return ServiceResult<ModuleExportFile>.Fail("Réservé aux modeurs.");

            // Export = lecture complète : brouillons d'un tiers exclus (module introuvable, et
            // mini-cours non visibles de l'appelant absents de l'archive), cf. ContentVisibility.
            ContentViewer viewer = ContentViewer.Of(actorId, actorRole);
            Module? root = await _context.Modules
                .AsNoTracking()
                .Where(ContentVisibility.Modules(viewer))
                .FirstOrDefaultAsync(m => m.Id == moduleId);
            if (root == null)
                return ServiceResult<ModuleExportFile>.NotFound("Module introuvable.");

            List<Lesson> visibleLessons = await _context.Lessons
                .AsNoTracking()
                .Where(l => l.ModuleId == root.Id)
                .Where(ContentVisibility.Lessons(viewer))
                .Include(l => l.ContentBlocks)
                .ToListAsync();
            root.Lessons = visibleLessons;
            List<Module> modules = new() { root };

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
                        blockNodes, lesson.Language));
                }

                nodes.Add(new ModuleNode(
                    module.Slug, module.Title, module.Summary, module.Order, module.Status.ToString(),
                    module.Language, lessonNodes));
            }

            ModuleExport export = new(
                ModuleArchiveCodec.SchemaVersion,
                new ExportMetadata(DateTime.UtcNow, ModuleArchiveCodec.AppVersion(), ModuleArchiveCodec.SourceInstance()),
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
                    JsonSerializer.Serialize(s, export, ModuleArchiveCodec.JsonOptions);

                foreach (string relativePath in mediaPaths)
                {
                    string fileName = Path.GetFileName(relativePath);
                    if (string.IsNullOrEmpty(fileName))
                        continue;

                    if (!UploadPaths.TryResolve(_env.WebRootPath, relativePath, out string fullPath)
                        || !File.Exists(fullPath))
                        continue; // hors uploads/ ou média manquant : ignoré (non bloquant)

                    ZipArchiveEntry mediaEntry = archive.CreateEntry(
                        $"{ModuleArchiveCodec.MediaFolder}/{fileName}", CompressionLevel.Optimal);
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
    }
}
