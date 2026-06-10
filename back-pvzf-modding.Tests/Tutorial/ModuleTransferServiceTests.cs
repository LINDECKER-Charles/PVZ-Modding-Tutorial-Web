using System.IO.Compression;
using System.Text;
using System.Text.Json;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Tests du service export/import (feature 14). Contexte EF InMemory isolé, FileUploadService
    /// réel sur un wwwroot temporaire, traitement d'image no-op. Couvre round-trip, idempotence,
    /// upsert, remap de groupe de traduction, rejet de schéma et validation des enums.
    /// </summary>
    public class ModuleTransferServiceTests : IDisposable
    {
        private const int ModderId = 1;
        private const int UserId = 2;

        private readonly AppDbContext _db;
        private readonly ModuleTransferService _svc;
        private readonly string _webRoot;

        public ModuleTransferServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"transfer-tests-{Guid.NewGuid()}")
                // Le provider InMemory ne supporte pas les transactions ; en prod (Npgsql) si.
                .ConfigureWarnings(w => w.Ignore(
                    Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            _db = new AppDbContext(options);

            _db.Users.AddRange(
                NewUser(ModderId, "modder", Roles.Moddeur),
                NewUser(UserId, "user", Roles.User));
            _db.SaveChanges();

            _webRoot = Path.Combine(Path.GetTempPath(), $"transfer-www-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_webRoot);

            IWebHostEnvironment env = new FakeEnv(_webRoot);
            IFileUploadService upload = new FileUploadService(env);

            _svc = new ModuleTransferService(
                _db, new SlugService(_db), upload, new NoOpImageProcessing(), env, new NoOpAudit());
        }

        // --- Round-trip export -> import ---

        [Fact]
        public async Task RoundTrip_RecreatesModuleLessonsBlocks_InOrder()
        {
            await SeedModuleAsync("prise-en-main", "fr");

            byte[] zip = await ExportZipAsync("prise-en-main");

            // Import sur une base vierge.
            ResetDb();
            ImportReport report = await ImportAsync(zip, "import.zip", "upsert");

            Assert.Equal("2.0", report.SchemaVersion);
            ModuleImportResult m = Assert.Single(report.Modules);
            Assert.Equal("created", m.Action);
            Assert.Equal(2, m.Lessons);

            Module module = await _db.Modules
                .Include(x => x.Lessons).ThenInclude(l => l.ContentBlocks)
                .SingleAsync(x => x.Slug == "prise-en-main");

            Assert.Equal("fr", module.Language);
            var lessons = module.Lessons.OrderBy(l => l.Order).ToList();
            Assert.Equal(new[] { "intro", "suite" }, lessons.Select(l => l.Slug).ToArray());

            var blocks = lessons[0].ContentBlocks.OrderBy(b => b.Order).ToList();
            Assert.Equal(new[] { 0, 1 }, blocks.Select(b => b.Order).ToArray());
            Assert.Equal(ContentBlockType.Markdown, blocks[0].Type);
            Assert.Equal(ContentBlockType.Code, blocks[1].Type);
            Assert.Equal("# Titre", blocks[0].Markdown);
            Assert.Equal("csharp", blocks[1].Language);
        }

        // --- Idempotence ---

        [Fact]
        public async Task DoubleImport_Upsert_IsIdempotent_NoDuplicate()
        {
            await SeedModuleAsync("idem", "fr");
            byte[] zip = await ExportZipAsync("idem");

            ResetDb();
            ImportReport first = await ImportAsync(zip, "a.zip", "upsert");
            ImportReport second = await ImportAsync(zip, "a.zip", "upsert");

            Assert.Equal("created", first.Modules[0].Action);
            Assert.Equal("updated", second.Modules[0].Action);

            Assert.Equal(1, await _db.Modules.CountAsync(m => m.Slug == "idem"));
            Assert.Equal(2, await _db.Lessons.CountAsync()); // pas de doublon de leçons
        }

        // --- Upsert met à jour ---

        [Fact]
        public async Task Import_Upsert_UpdatesExistingModule()
        {
            await SeedModuleAsync("maj", "fr");
            byte[] zip = await ExportZipAsync("maj");

            // Modifie le titre en base après export.
            Module existing = await _db.Modules.SingleAsync(m => m.Slug == "maj");
            existing.Title = "Ancien titre";
            await _db.SaveChangesAsync();

            ImportReport report = await ImportAsync(zip, "maj.zip", "upsert");

            Assert.Equal("updated", report.Modules[0].Action);
            Module after = await _db.Modules.SingleAsync(m => m.Slug == "maj");
            Assert.Equal("Module maj", after.Title); // restauré depuis l'archive
        }

        // --- Mode create : conflit de slug suffixé ---

        [Fact]
        public async Task Import_Create_SuffixesSlugOnConflict()
        {
            await SeedModuleAsync("conflit", "fr");
            byte[] zip = await ExportZipAsync("conflit");

            ImportReport report = await ImportAsync(zip, "conflit.zip", "create");

            Assert.Equal("created", report.Modules[0].Action);
            Assert.Equal("conflit-2", report.Modules[0].Slug);
            Assert.NotEmpty(report.Warnings);
            Assert.Equal(2, await _db.Modules.CountAsync());
        }

        // --- Remap TranslationGroupId : nouveau Guid, pas l'ancien ---

        [Fact]
        public async Task Import_RemapsTranslationGroupId_NotTheOriginalGuid()
        {
            Guid original = Guid.NewGuid();
            await SeedModuleAsync("trad", "fr", translationGroup: original);
            byte[] zip = await ExportZipAsync("trad");

            ResetDb();
            await ImportAsync(zip, "trad.zip", "upsert");

            Module module = await _db.Modules.SingleAsync(m => m.Slug == "trad");
            Assert.NotNull(module.TranslationGroupId);
            Assert.NotEqual(original, module.TranslationGroupId);
        }

        [Fact]
        public async Task Import_ReusesExistingGroupGuid_ForSameSlugAndLanguage()
        {
            await SeedModuleAsync("rejoint", "fr", translationGroup: Guid.NewGuid());
            byte[] zip = await ExportZipAsync("rejoint");

            // Module déjà en base avec un groupe distinct ; l'import doit le réutiliser.
            ResetDb();
            Guid baseGroup = Guid.NewGuid();
            await SeedModuleAsync("rejoint", "fr", translationGroup: baseGroup);

            await ImportAsync(zip, "rejoint.zip", "upsert");

            Module module = await _db.Modules.SingleAsync(m => m.Slug == "rejoint");
            Assert.Equal(baseGroup, module.TranslationGroupId);
        }

        // --- schemaVersion incompatible rejeté ---

        [Fact]
        public async Task Import_IncompatibleSchemaVersion_IsRejected()
        {
            // 2.0 et 1.0 sont supportées (rétro-compat PP-T3) : on teste une version réellement inconnue.
            byte[] json = BuildJsonArchive(schemaVersion: "9.9", slug: "x", lang: "fr");
            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(json), "x.json", "upsert");

            Assert.False(res.Success);
            Assert.Contains("schéma", res.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, await _db.Modules.CountAsync());
        }

        [Fact]
        public async Task Preview_IncompatibleSchema_ReturnsCompatibleFalse()
        {
            byte[] json = BuildJsonArchive(schemaVersion: "9.9", slug: "p", lang: "fr");
            ServiceResult<ImportPreview> res = await _svc.PreviewAsync(
                Roles.Moddeur, new MemoryStream(json), "p.json");

            Assert.True(res.Success);
            Assert.False(res.Data!.Compatible);
            Assert.Single(res.Data.Modules);
        }

        // --- Validation : type de bloc inconnu rejeté ---

        [Fact]
        public async Task Import_UnknownBlockType_IsRejected()
        {
            byte[] json = BuildJsonArchive("1.0", "bad", "fr", blockType: "hologram");
            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(json), "bad.json", "upsert");

            Assert.False(res.Success);
            Assert.Contains("bloc", res.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, await _db.Modules.CountAsync());
        }

        // --- Rôle ---

        [Fact]
        public async Task Export_AsUser_IsRejected()
        {
            await SeedModuleAsync("role", "fr");
            int id = (await _db.Modules.SingleAsync(m => m.Slug == "role")).Id;

            ServiceResult<ModuleExportFile> res = await _svc.ExportAsync(UserId, Roles.User, id, false);
            Assert.False(res.Success);
        }

        // --- Réécriture d'URL média (sans fichier réel) ---

        [Fact]
        public async Task Import_RewritesMediaUrls_WhenMediaPresent()
        {
            // Construit une archive zip contenant un PNG et un bloc image le référençant.
            byte[] png = MinimalPng();
            string oldName = "oldguid.png";
            string imagesJson =
                $"[{{\"url\":\"uploads/lesson-media/{oldName}\",\"alt\":\"x\"}}]";

            ModuleExport export = new(
                "1.0",
                new ExportMetadata(DateTime.UtcNow, null, null),
                new[]
                {
                    new ModuleNode("media-mod", "Media", null, 0, "Draft", "fr", null, new[]
                    {
                        new LessonNode("l1", "L1", null, "", 0, "Draft", null, null, null, new[]
                        {
                            new BlockNode("Image", 0, ImagesJson: imagesJson)
                        })
                    })
                });

            byte[] zip = ZipWith(export, (oldName, png));

            ImportReport report = await ImportAsync(zip, "media.zip", "upsert");

            Assert.Equal(1, report.MediaImported);

            ContentBlock block = await _db.ContentBlocks.SingleAsync();
            Assert.DoesNotContain(oldName, block.ImagesJson);          // ancien guid réécrit
            // Réécrit sous le dossier lesson de l'importeur (feature 40).
            Assert.Contains($"uploads/users/{ModderId}/lesson/", block.ImagesJson!);
            // Le fichier réécrit existe physiquement.
            string newRel = ExtractUrl(block.ImagesJson!).Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.Combine(_webRoot, newRel);
            Assert.True(File.Exists(fullPath), $"Fichier attendu introuvable : {fullPath}");
        }

        // =====================================================================================
        // Helpers
        // =====================================================================================

        private async Task SeedModuleAsync(string slug, string lang, Guid? translationGroup = null)
        {
            Module module = new()
            {
                Slug = slug,
                Title = $"Module {slug}",
                Summary = "résumé",
                Order = 0,
                Status = ContentStatus.Draft,
                Language = lang,
                TranslationGroupId = translationGroup,
                AuthorId = ModderId,
                CreatedAt = DateTime.UtcNow,
                Lessons = new List<Lesson>
                {
                    new()
                    {
                        Slug = "intro", Title = "Intro", BodyMarkdown = "", Order = 0, Language = lang,
                        Status = ContentStatus.Draft, AuthorId = ModderId, CreatedAt = DateTime.UtcNow,
                        ContentBlocks = new List<ContentBlock>
                        {
                            new() { Order = 0, Type = ContentBlockType.Markdown, Markdown = "# Titre" },
                            new() { Order = 1, Type = ContentBlockType.Code, Code = "x", Language = "csharp" }
                        }
                    },
                    new()
                    {
                        Slug = "suite", Title = "Suite", BodyMarkdown = "", Order = 1, Language = lang,
                        Status = ContentStatus.Draft, AuthorId = ModderId, CreatedAt = DateTime.UtcNow
                    }
                }
            };
            _db.Modules.Add(module);
            await _db.SaveChangesAsync();
        }

        private async Task<byte[]> ExportZipAsync(string slug)
        {
            int id = (await _db.Modules.AsNoTracking().SingleAsync(m => m.Slug == slug)).Id;
            ServiceResult<ModuleExportFile> res = await _svc.ExportAsync(ModderId, Roles.Moddeur, id, false);
            Assert.True(res.Success, res.Message);
            return res.Data!.Bytes;
        }

        private async Task<ImportReport> ImportAsync(byte[] bytes, string fileName, string mode)
        {
            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(bytes), fileName, mode);
            Assert.True(res.Success, res.Message);
            return res.Data!;
        }

        private void ResetDb()
        {
            _db.ContentBlocks.RemoveRange(_db.ContentBlocks);
            _db.Lessons.RemoveRange(_db.Lessons);
            _db.Modules.RemoveRange(_db.Modules);
            _db.SaveChanges();
        }

        private static byte[] BuildJsonArchive(string schemaVersion, string slug, string lang, string blockType = "Markdown")
        {
            // Archive 1.x : langue au niveau module, leçon SANS langue (propagée à l'import).
            // Archive 2.0+ : langue portée par la leçon (nouveau modèle PP-T3).
            bool legacy = schemaVersion == "1.0";
            ModuleExport export = new(
                schemaVersion,
                new ExportMetadata(DateTime.UtcNow, null, null),
                new[]
                {
                    new ModuleNode(slug, "Titre", null, 0, "Draft", lang, null, new[]
                    {
                        new LessonNode("l", "Leçon", null, "", 0, "Draft", null, null, null, new[]
                        {
                            new BlockNode(blockType, 0, Markdown: "x")
                        }, legacy ? null : lang)
                    })
                });

            var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(export, opts));
        }

        private static byte[] ZipWith(ModuleExport export, params (string name, byte[] content)[] media)
        {
            var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            using var ms = new MemoryStream();
            using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                ZipArchiveEntry json = archive.CreateEntry("module.json");
                using (Stream s = json.Open())
                    JsonSerializer.Serialize(s, export, opts);

                foreach ((string name, byte[] content) in media)
                {
                    ZipArchiveEntry e = archive.CreateEntry($"media/{name}");
                    using Stream s = e.Open();
                    s.Write(content, 0, content.Length);
                }
            }
            return ms.ToArray();
        }

        private static string ExtractUrl(string imagesJson)
        {
            using JsonDocument doc = JsonDocument.Parse(imagesJson);
            return doc.RootElement[0].GetProperty("url").GetString()!;
        }

        /// <summary>PNG 1x1 transparent valide (signature reconnue par FileUploadService).</summary>
        private static byte[] MinimalPng() => Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAAC0lEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

        private static User NewUser(int id, string slug, string role) => new()
        {
            Id = id,
            Email = $"{slug}@test.local",
            Slug = slug,
            Username = slug,
            Password = "x",
            Role = role
        };

        public void Dispose()
        {
            _db.Dispose();
            try { Directory.Delete(_webRoot, recursive: true); } catch { /* best-effort */ }
            GC.SuppressFinalize(this);
        }

        private sealed class NoOpAudit : IAuditLogger
        {
            public Task LogAsync(string action, int? userId, string message) => Task.CompletedTask;
            public Task LogAsync(AuditLogEntry entry) => Task.CompletedTask;
        }

        private sealed class NoOpImageProcessing : IImageProcessingService
        {
            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath) =>
                Task.FromResult(new ImageDerivativesResult(relativeOriginalPath, "", 1, 1));

            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath, IReadOnlyCollection<int> targetWidths) =>
                Task.FromResult(new ImageDerivativesResult(relativeOriginalPath, "", 1, 1));
        }

        private sealed class FakeEnv : IWebHostEnvironment
        {
            public FakeEnv(string webRoot)
            {
                WebRootPath = webRoot;
                ContentRootPath = webRoot;
            }

            public string WebRootPath { get; set; }
            public IFileProvider WebRootFileProvider { get; set; } = null!;
            public string ApplicationName { get; set; } = "tests";
            public IFileProvider ContentRootFileProvider { get; set; } = null!;
            public string ContentRootPath { get; set; }
            public string EnvironmentName { get; set; } = "Development";
        }
    }
}
