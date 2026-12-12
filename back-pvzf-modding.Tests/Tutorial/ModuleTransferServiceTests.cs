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
using BoilerplateJWT.Tests.TestDoubles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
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
        private readonly RecordingAudit _audit = new();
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
            IFileUploadService upload = new FileUploadService(env, new ImageDecodeGuard());
            IImageProcessingService imaging = new NoOpImageProcessing();
            IAuditLogger audit = _audit;

            // Façade construite avec les VRAIS sous-services (mêmes collaborateurs qu'avant le
            // découpage) : la couverture reste de bout en bout.
            _svc = new ModuleTransferService(
                new ModuleExportService(_db, env, audit),
                new ModuleImportService(_db, upload, imaging, new LessonVersioningService(_db, audit), audit),
                new ModuleDuplicationService(_db, new SlugService(_db), upload, imaging, env, audit));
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

        [Fact]
        public async Task Import_Create_SuffixesConflictingLessonSlugs()
        {
            await SeedModuleAsync("conflit", "fr");
            byte[] zip = await ExportZipAsync("conflit");

            ImportReport report = await ImportAsync(zip, "conflit.zip", "create");

            Module copy = await _db.Modules.Include(m => m.Lessons).SingleAsync(m => m.Slug == "conflit-2");
            Assert.Equal(new[] { "intro-2", "suite-2" }, copy.Lessons.OrderBy(l => l.Order).Select(l => l.Slug));
            Assert.Contains(report.Warnings, w => w.Contains("'intro'"));
        }

        // --- Unicité du slug toutes langues confondues (IX_Modules_Slug / IX_Lessons_Slug) ---

        [Fact]
        public async Task Import_Upsert_SlugUsedInAnotherLanguage_CreatesSuffixedModule()
        {
            await SeedModuleAsync("partage", "fr");

            ImportReport report = await ImportAsync(ModuleArchive(("partage", "en", "lecon-en")), "en.json", "upsert");

            ModuleImportResult imported = Assert.Single(report.Modules);
            Assert.Equal(("created", "partage-2"), (imported.Action, imported.Slug));
            Module french = await _db.Modules.SingleAsync(m => m.Slug == "partage");
            Assert.Equal(("Module partage", "fr"), (french.Title, french.Language));
            Assert.Equal("en", (await _db.Modules.SingleAsync(m => m.Slug == "partage-2")).Language);
        }

        [Fact]
        public async Task Import_SameSlugsTwiceInOneArchive_SuffixesTheSecondModuleAndItsLessons()
        {
            ImportReport report = await ImportAsync(
                ModuleArchive(("double", "fr", "lecon"), ("double", "en", "lecon")), "double.json", "upsert");

            Assert.Equal(
                new[] { ("created", "double"), ("created", "double-2") },
                report.Modules.Select(m => (m.Action, m.Slug)));
            Assert.Equal(
                new[] { "lecon", "lecon-2" },
                (await _db.Lessons.Select(l => l.Slug).ToListAsync()).Order());
        }

        [Fact]
        public async Task Import_SameSlugsThriceInOneArchive_NeverReusesASuffix()
        {
            // Rien n'est encore en base pendant l'import : un suffixe attribué doit rester réservé,
            // sinon le troisième module et sa leçon reprennent le « -2 » du deuxième.
            ImportReport report = await ImportAsync(
                ModuleArchive(("triple", "fr", "lecon"), ("triple", "en", "lecon"), ("triple", "es", "lecon")),
                "triple.json", "upsert");

            Assert.Equal(new[] { "triple", "triple-2", "triple-3" }, report.Modules.Select(m => m.Slug));
            Assert.Equal(
                new[] { "lecon", "lecon-2", "lecon-3" },
                (await _db.Lessons.Select(l => l.Slug).ToListAsync()).Order());
        }

        [Fact]
        public async Task Import_ConflictOnMaxLengthSlug_StaysWithinColumnLength()
        {
            string longSlug = new('m', 80);
            await SeedModuleAsync(longSlug, "fr");

            ImportReport report = await ImportAsync(ModuleArchive((longSlug, "fr", new string('l', 90))), "long.json", "create");

            string suffixed = Assert.Single(report.Modules).Slug;
            Assert.Equal(80, suffixed.Length);
            Assert.EndsWith("-2", suffixed);
        }

        // --- Brouillons d'un tiers : jamais exportés, écrasés ni dupliqués par un import ---

        [Fact]
        public async Task Import_UpsertByThirdParty_KeepsAuthorDraftLessons()
        {
            const int otherModderId = 3;
            _db.Users.Add(NewUser(otherModderId, "other-modder", Roles.Moddeur));
            await SeedModuleAsync("partage", "fr");
            Module shared = await _db.Modules.Include(m => m.Lessons).SingleAsync(m => m.Slug == "partage");
            shared.Status = ContentStatus.Published;
            shared.Lessons.Single(l => l.Slug == "intro").Status = ContentStatus.Published;
            await _db.SaveChangesAsync();

            // L'export d'un tiers ne contient que ce qu'il voit : le brouillon « suite » en est absent.
            ServiceResult<ModuleExportFile> export = await _svc.ExportAsync(otherModderId, Roles.Moddeur, shared.Id);
            Assert.True(export.Success, export.Message);
            ServiceResult<ImportReport> upsert = await _svc.ImportAsync(
                otherModderId, Roles.Moddeur, new MemoryStream(export.Data!.Bytes), "partage.zip", "upsert");
            Assert.True(upsert.Success, upsert.Message);
            Assert.Equal(1, upsert.Data!.Modules[0].Lessons);

            // Même avec l'archive de l'auteur, le brouillon conservé n'est ni écrasé ni réattribué.
            byte[] authorZip = await ExportZipAsync("partage");
            ServiceResult<ImportReport> again = await _svc.ImportAsync(
                otherModderId, Roles.Moddeur, new MemoryStream(authorZip), "auteur.zip", "upsert");
            Assert.True(again.Success, again.Message);

            List<Lesson> lessons = await _db.Lessons.AsNoTracking().Where(l => l.ModuleId == shared.Id).ToListAsync();
            Lesson draft = Assert.Single(lessons, l => l.Slug == "suite");
            Assert.Equal(ModderId, draft.AuthorId);
            Assert.Contains(lessons, l => l.Slug == "suite-2" && l.AuthorId == otherModderId);
        }

        // --- Import par un tiers : jamais d'appropriation, mêmes règles que l'éditeur ---

        [Fact]
        public async Task Import_UpsertByThirdPartyModder_RevisesInPlace_WithoutTakingAuthorship()
        {
            const int otherModderId = 3;
            _db.Users.Add(NewUser(otherModderId, "other-modder", Roles.Moddeur));
            Module shared = await SeedPublishedAsync("collectif");
            int introId = shared.Lessons.Single(l => l.Slug == "intro").Id;

            ServiceResult<ModuleExportFile> export = await _svc.ExportAsync(otherModderId, Roles.Moddeur, shared.Id);
            ServiceResult<ImportReport> result = await _svc.ImportAsync(
                otherModderId, Roles.Moddeur, new MemoryStream(export.Data!.Bytes), "collectif.zip", "upsert");
            Assert.True(result.Success, result.Message);

            // Même mini-cours (Id), même auteur : la réécriture est une révision, pas une reprise.
            Lesson intro = await _db.Lessons.AsNoTracking().SingleAsync(l => l.Slug == "intro");
            Assert.Equal(introId, intro.Id);
            Assert.Equal(ModderId, intro.AuthorId);
            Assert.Equal(ModderId, (await _db.Modules.AsNoTracking().SingleAsync(m => m.Id == shared.Id)).AuthorId);

            // Même historique et même audit que l'éditeur, imputés au tiers.
            LessonVersion version = Assert.Single(
                await _db.LessonVersions.AsNoTracking().Where(v => v.LessonId == introId).ToListAsync());
            Assert.Equal(otherModderId, version.EditorId);
            Assert.Contains(_audit.Entries,
                e => e.Action == "LESSON_UPDATED" && e.UserId == otherModderId && e.Message.Contains($"#{introId} "));
            Assert.Contains(_audit.Entries, e => e.Action == "MODULE_UPDATED" && e.UserId == otherModderId);
        }

        [Theory]
        [InlineData(Roles.Moddeur, false)]
        [InlineData(Roles.Admin, true)]
        public async Task Import_Upsert_LessonMissingFromArchive_IsDeletedOnlyByAnAdmin(string role, bool deleted)
        {
            const int actorId = 4;
            _db.Users.Add(NewUser(actorId, "actor", role));
            await SeedPublishedAsync("partiel");
            byte[] zip = ZipWith(new ModuleExport(
                "2.0",
                new ExportMetadata(DateTime.UtcNow, null, null),
                new[]
                {
                    new ModuleNode("partiel", "Module partiel", null, 0, "Published", "fr", new[]
                    {
                        new LessonNode("intro", "Intro", null, "", 0, "Published", null, null, new[]
                        {
                            new BlockNode("Markdown", 0, Markdown: "# Révisé")
                        }, "fr")
                    })
                }));

            ServiceResult<ImportReport> result = await _svc.ImportAsync(
                actorId, role, new MemoryStream(zip), "partiel.zip", "upsert");

            Assert.True(result.Success, result.Message);
            Assert.Equal(!deleted, await _db.Lessons.AnyAsync(l => l.Slug == "suite"));
            if (deleted)
                Assert.Contains(_audit.Entries, e => e.Action == "LESSON_DELETED" && e.UserId == actorId);
            else
                Assert.Contains(result.Data!.Warnings, w => w.Contains("'suite'") && w.Contains("conservé"));
        }

        [Fact]
        public async Task Import_BlockRefusedByTheEditorRules_FailsTheImport()
        {
            await SeedPublishedAsync("regles");
            byte[] zip = ZipWith(new ModuleExport(
                "2.0",
                new ExportMetadata(DateTime.UtcNow, null, null),
                new[]
                {
                    new ModuleNode("regles", "Module règles", null, 0, "Published", "fr", new[]
                    {
                        new LessonNode("intro", "Intro", null, "", 0, "Published", null, null, new[]
                        {
                            // Hôte d'image hors liste blanche : refusé par l'éditeur, donc par l'import.
                            new BlockNode("Image", 0, ImagesJson: "[{\"url\":\"https://tracker.example/p.png\",\"alt\":\"x\"}]")
                        }, "fr")
                    })
                }));

            ServiceResult<ImportReport> result = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(zip), "regles.zip", "upsert");

            Assert.False(result.Success);
            Assert.Contains("'intro'", result.Message);
            Assert.DoesNotContain(_audit.Entries, e => e.Action == "LESSON_UPDATED");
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

            ServiceResult<ModuleExportFile> res = await _svc.ExportAsync(UserId, Roles.User, id);
            Assert.False(res.Success);
        }

        // --- Réécriture d'URL média (sans fichier réel) ---

        [Fact]
        public async Task Import_RewritesMediaUrls_WhenMediaPresent()
        {
            // Construit une archive zip contenant un PNG et un bloc image le référençant.
            byte[] png = TestImages.MinimalPng();
            string oldName = "oldguid.png";
            string imagesJson =
                $"[{{\"url\":\"uploads/lesson-media/{oldName}\",\"alt\":\"x\"}}]";

            ModuleExport export = new(
                "1.0",
                new ExportMetadata(DateTime.UtcNow, null, null),
                new[]
                {
                    new ModuleNode("media-mod", "Media", null, 0, "Draft", "fr", new[]
                    {
                        new LessonNode("l1", "L1", null, "", 0, "Draft", null, null, new[]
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

        private async Task SeedModuleAsync(string slug, string lang)
        {
            Module module = new()
            {
                Slug = slug,
                Title = $"Module {slug}",
                Summary = "résumé",
                Order = 0,
                Status = ContentStatus.Draft,
                Language = lang,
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

        /// <summary>Module de l'auteur publié, avec ses deux mini-cours « intro » et « suite ».</summary>
        private async Task<Module> SeedPublishedAsync(string slug)
        {
            await SeedModuleAsync(slug, "fr");
            Module module = await _db.Modules.Include(m => m.Lessons).SingleAsync(m => m.Slug == slug);
            module.Status = ContentStatus.Published;
            foreach (Lesson lesson in module.Lessons)
                lesson.Status = ContentStatus.Published;
            await _db.SaveChangesAsync();
            return module;
        }

        private async Task<byte[]> ExportZipAsync(string slug)
        {
            int id = (await _db.Modules.AsNoTracking().SingleAsync(m => m.Slug == slug)).Id;
            ServiceResult<ModuleExportFile> res = await _svc.ExportAsync(ModderId, Roles.Moddeur, id);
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
                    new ModuleNode(slug, "Titre", null, 0, "Draft", lang, new[]
                    {
                        new LessonNode("l", "Leçon", null, "", 0, "Draft", null, null, new[]
                        {
                            new BlockNode(blockType, 0, Markdown: "x")
                        }, legacy ? null : lang)
                    })
                });

            var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(export, opts));
        }

        /// <summary>Archive JSON 2.0 : un module par entrée, une leçon chacun.</summary>
        private static byte[] ModuleArchive(params (string slug, string lang, string lessonSlug)[] modules)
        {
            ModuleExport export = new(
                "2.0",
                new ExportMetadata(DateTime.UtcNow, null, null),
                modules.Select(m => new ModuleNode(m.slug, $"Titre {m.lang}", null, 0, "Draft", m.lang, new[]
                {
                    new LessonNode(m.lessonSlug, "Leçon", null, "", 0, "Draft", null, null,
                        new[] { new BlockNode("Markdown", 0, Markdown: "x") }, m.lang)
                })).ToArray());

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

        private sealed class RecordingAudit : IAuditLogger
        {
            public List<(string Action, int? UserId, string Message)> Entries { get; } = new();

            public Task LogAsync(string action, int? userId, string message)
            {
                Entries.Add((action, userId, message));
                return Task.CompletedTask;
            }

            public Task LogAsync(AuditLogEntry entry) => LogAsync(entry.Action, entry.UserId, entry.Message ?? string.Empty);
        }

        private sealed class NoOpImageProcessing : IImageProcessingService
        {
            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath) =>
                Task.FromResult(new ImageDerivativesResult(relativeOriginalPath, "", 1, 1));

            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath, IReadOnlyCollection<int> targetWidths) =>
                Task.FromResult(new ImageDerivativesResult(relativeOriginalPath, "", 1, 1));

            public Task<string?> GetOrCreateVariantAsync(string relativeOriginalPath, int maxDimension) =>
                Task.FromResult<string?>(null);
        }
    }
}
