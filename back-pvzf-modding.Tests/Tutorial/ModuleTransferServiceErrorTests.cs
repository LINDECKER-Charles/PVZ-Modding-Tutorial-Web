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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Complément de <see cref="ModuleTransferServiceTests"/> centré sur les chemins d'erreur et
    /// la traduction par copie (feature 37) : gardes de rôle, archives hostiles (path-traversal,
    /// module.json manquant, JSON corrompu), validation stricte du payload (bornes, enums),
    /// médias invalides (extension refusée / magic-number) avec rollback, export des médias
    /// (présents / manquants) et clonage complet d'un module avec réécriture des URLs.
    /// </summary>
    public sealed class ModuleTransferServiceErrorTests : IDisposable
    {
        private const int ModderId = 1;
        private const int UserId = 2;

        private readonly AppDbContext _db;
        private readonly ModuleTransferService _svc;
        private readonly string _webRoot;

        public ModuleTransferServiceErrorTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"transfer-err-tests-{Guid.NewGuid()}")
                .ConfigureWarnings(w => w.Ignore(
                    Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            _db = new AppDbContext(options);

            _db.Users.AddRange(
                NewUser(ModderId, "modder", Roles.Moddeur),
                NewUser(UserId, "user", Roles.User));
            _db.SaveChanges();

            _webRoot = Path.Combine(Path.GetTempPath(), $"transfer-err-www-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_webRoot);

            IWebHostEnvironment env = new FakeEnv(_webRoot);
            IFileUploadService upload = new FileUploadService(env);

            _svc = new ModuleTransferService(
                _db, new SlugService(_db), upload, new NoOpImageProcessing(), env, new NoOpAudit());
        }

        public void Dispose()
        {
            _db.Dispose();
            try { Directory.Delete(_webRoot, recursive: true); } catch { /* best-effort */ }
            GC.SuppressFinalize(this);
        }

        // ===================================== EXPORT =====================================

        [Fact]
        public async Task Export_ModuleNotFound_Fails()
        {
            ServiceResult<ModuleExportFile> res = await _svc.ExportAsync(ModderId, Roles.Moddeur, 999, false);
            Assert.False(res.Success);
            Assert.Contains("introuvable", res.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Export_WithTranslations_IncludesAllGroupSiblings()
        {
            Guid group = Guid.NewGuid();
            Module fr = SeedModule("groupe-fr", "fr", group: group);
            SeedModule("groupe-en", "en", group: group);
            SeedModule("isole", "de"); // hors groupe : exclu

            ServiceResult<ModuleExportFile> res =
                await _svc.ExportAsync(ModderId, Roles.Moddeur, fr.Id, withTranslations: true);

            Assert.True(res.Success, res.Message);
            ModuleExport export = ReadModuleJson(res.Data!.Bytes);
            Assert.Equal(2, export.Modules.Count);
            Assert.Contains(export.Modules, m => m.Slug == "groupe-fr");
            Assert.Contains(export.Modules, m => m.Slug == "groupe-en");
        }

        [Fact]
        public async Task Export_EmbedsExistingMedia_AndSkipsMissingFiles()
        {
            // Un média présent sur disque, un manquant : seul le présent est embarqué.
            WriteWebRootFile("uploads/lesson-media/present.png", MinimalPng());
            string imagesJson =
                "[{\"url\":\"uploads/lesson-media/present.png\",\"alt\":\"a\"}," +
                "{\"url\":\"uploads/lesson-media/missing.png\",\"alt\":\"b\"}]";

            Module module = SeedModule("media-export", "fr", imagesJson: imagesJson);

            ServiceResult<ModuleExportFile> res =
                await _svc.ExportAsync(ModderId, Roles.Moddeur, module.Id, false);

            Assert.True(res.Success, res.Message);
            using var archive = new ZipArchive(new MemoryStream(res.Data!.Bytes), ZipArchiveMode.Read);
            Assert.NotNull(archive.GetEntry("media/present.png"));
            Assert.Null(archive.GetEntry("media/missing.png"));
        }

        // ===================================== PREVIEW =====================================

        [Fact]
        public async Task Preview_AsUser_IsRejected()
        {
            ServiceResult<ImportPreview> res =
                await _svc.PreviewAsync(Roles.User, new MemoryStream(ValidJson()), "x.json");
            Assert.False(res.Success);
        }

        [Fact]
        public async Task Preview_CorruptJson_Fails()
        {
            byte[] garbage = Encoding.UTF8.GetBytes("{not-json");
            ServiceResult<ImportPreview> res =
                await _svc.PreviewAsync(Roles.Moddeur, new MemoryStream(garbage), "x.json");

            Assert.False(res.Success);
            Assert.Contains("JSON", res.Message);
        }

        [Fact]
        public async Task Preview_ZipWithoutModuleJson_Fails()
        {
            byte[] zip = ZipOf(("media/a.png", MinimalPng()));
            ServiceResult<ImportPreview> res =
                await _svc.PreviewAsync(Roles.Moddeur, new MemoryStream(zip), "x.zip");

            Assert.False(res.Success);
            Assert.Contains("module.json", res.Message);
        }

        [Fact]
        public async Task Preview_PathTraversalEntry_IsRejected()
        {
            byte[] zip = ZipOf(("../evil.png", MinimalPng()));
            ServiceResult<ImportPreview> res =
                await _svc.PreviewAsync(Roles.Moddeur, new MemoryStream(zip), "x.zip");

            Assert.False(res.Success);
            Assert.Contains("sécurisée", res.Message);
        }

        // ===================================== IMPORT : gardes =====================================

        [Fact]
        public async Task Import_AsUser_IsRejected()
        {
            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                UserId, Roles.User, new MemoryStream(ValidJson()), "x.json", "upsert");
            Assert.False(res.Success);
        }

        [Fact]
        public async Task Import_InvalidMode_Fails()
        {
            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(ValidJson()), "x.json", "merge");

            Assert.False(res.Success);
            Assert.Contains("Mode", res.Message);
        }

        [Fact]
        public async Task Import_MissingSchemaVersion_Fails()
        {
            byte[] json = JsonOf(new ModuleExport(
                "", new ExportMetadata(DateTime.UtcNow, null, null), new[] { ValidModuleNode("x") }));

            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(json), "x.json", "upsert");

            Assert.False(res.Success);
            Assert.Contains("schemaVersion", res.Message);
        }

        [Fact]
        public async Task Import_NoModules_Fails()
        {
            byte[] json = JsonOf(new ModuleExport(
                "2.0", new ExportMetadata(DateTime.UtcNow, null, null), Array.Empty<ModuleNode>()));

            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(json), "x.json", "upsert");

            Assert.False(res.Success);
            Assert.Contains("Aucun module", res.Message);
        }

        // ===================================== IMPORT : validation du payload =====================================

        [Fact]
        public async Task Import_ModuleWithoutSlug_Fails()
        {
            await AssertImportFails(ExportWith(ValidModuleNode(" ")), "slug");
        }

        [Fact]
        public async Task Import_ModuleTitleTooLong_Fails()
        {
            ModuleNode node = ValidModuleNode("long") with { Title = new string('x', 151) };
            await AssertImportFails(ExportWith(node), "dépasse");
        }

        [Fact]
        public async Task Import_LessonWithoutSlug_Fails()
        {
            ModuleNode node = ValidModuleNode("m") with
            {
                Lessons = new[] { ValidLessonNode(" ") }
            };
            await AssertImportFails(ExportWith(node), "leçon sans slug");
        }

        [Fact]
        public async Task Import_DifficultyOutOfBounds_Fails()
        {
            ModuleNode node = ValidModuleNode("m") with
            {
                Lessons = new[] { ValidLessonNode("l") with { Difficulty = 9 } }
            };
            await AssertImportFails(ExportWith(node), "difficulté");
        }

        [Fact]
        public async Task Import_UnknownStatus_Fails()
        {
            ModuleNode node = ValidModuleNode("m") with { Status = "SuperSecret" };
            await AssertImportFails(ExportWith(node), "Statut inconnu");
        }

        [Fact]
        public async Task Import_UnknownVideoProvider_Fails()
        {
            ModuleNode node = ValidModuleNode("m") with
            {
                Lessons = new[]
                {
                    ValidLessonNode("l") with
                    {
                        Blocks = new[] { new BlockNode("Video", 0, VideoProvider: "myspace") }
                    }
                }
            };
            await AssertImportFails(ExportWith(node), "vidéo");
        }

        // ===================================== IMPORT : médias =====================================

        [Fact]
        public async Task Import_MediaWithDisallowedExtension_IsIgnoredWithWarning()
        {
            byte[] zip = ZipOf(
                ("module.json", JsonOf(ExportWith(ValidModuleNode("m")))),
                ("media/payload.exe", new byte[] { 0x4D, 0x5A }));

            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(zip), "x.zip", "upsert");

            Assert.True(res.Success, res.Message);
            Assert.Equal(0, res.Data!.MediaImported);
            Assert.Contains(res.Data.Warnings, w => w.Contains("payload.exe"));
        }

        [Fact]
        public async Task Import_MediaWithInvalidMagicNumber_FailsAndRollsBack()
        {
            // .png annoncé mais contenu arbitraire : rejeté par la validation magic-number,
            // l'import échoue net et rien n'est persisté.
            byte[] zip = ZipOf(
                ("module.json", JsonOf(ExportWith(ValidModuleNode("m")))),
                ("media/fake.png", Encoding.UTF8.GetBytes("definitely not a png")));

            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(zip), "x.zip", "upsert");

            Assert.False(res.Success);
            Assert.Contains("fake.png", res.Message);
            Assert.Equal(0, await _db.Modules.CountAsync());
        }

        // ===================================== TRANSLATE (feature 37) =====================================

        [Fact]
        public async Task Translate_ModuleNotFound_Fails()
        {
            ServiceResult<string> res = await _svc.TranslateModuleAsync(ModderId, Roles.Moddeur, 999, "en");
            Assert.False(res.Success);
        }

        [Fact]
        public async Task Translate_NonContributorNonAuthor_Fails()
        {
            Module source = SeedModule("garde", "fr");
            ServiceResult<string> res = await _svc.TranslateModuleAsync(UserId, Roles.User, source.Id, "en");
            Assert.False(res.Success);
            Assert.Contains("autorisée", res.Message);
        }

        [Fact]
        public async Task Translate_UnsupportedLanguage_Fails()
        {
            Module source = SeedModule("lang", "fr");
            ServiceResult<string> res = await _svc.TranslateModuleAsync(ModderId, Roles.Moddeur, source.Id, "xx");
            Assert.False(res.Success);
            Assert.Contains("Langue", res.Message);
        }

        [Fact]
        public async Task Translate_SameLanguage_Fails()
        {
            Module source = SeedModule("meme", "fr");
            ServiceResult<string> res = await _svc.TranslateModuleAsync(ModderId, Roles.Moddeur, source.Id, "fr");
            Assert.False(res.Success);
        }

        [Fact]
        public async Task Translate_LanguageAlreadyInGroup_Fails()
        {
            Guid group = Guid.NewGuid();
            Module fr = SeedModule("v-fr", "fr", group: group);
            SeedModule("v-en", "en", group: group);

            ServiceResult<string> res = await _svc.TranslateModuleAsync(ModderId, Roles.Moddeur, fr.Id, "en");

            Assert.False(res.Success);
            Assert.Contains("existe déjà", res.Message);
        }

        [Fact]
        public async Task Translate_Success_ClonesLessonsBlocks_AssignsGroup_AndRewritesMedia()
        {
            // Média réel référencé par un bloc : il doit être COPIÉ (fichiers indépendants)
            // et l'URL réécrite vers le dossier de l'auteur de la copie.
            WriteWebRootFile("uploads/lesson-media/visu.png", MinimalPng());
            string imagesJson = "[{\"url\":\"uploads/lesson-media/visu.png\",\"alt\":\"x\"}]";

            Module source = SeedModule("origine", "fr", imagesJson: imagesJson);
            Assert.Null(source.TranslationGroupId);

            ServiceResult<string> res = await _svc.TranslateModuleAsync(ModderId, Roles.Moddeur, source.Id, "en");

            Assert.True(res.Success, res.Message);
            string newSlug = res.Data!;
            Assert.NotEqual("origine", newSlug);

            Module clone = await _db.Modules
                .Include(m => m.Lessons).ThenInclude(l => l.ContentBlocks)
                .SingleAsync(m => m.Slug == newSlug);

            // Brouillon forcé, langue cible, auteur = appelant, groupe partagé avec la source.
            Assert.Equal(ContentStatus.Draft, clone.Status);
            Assert.Equal("en", clone.Language);
            Assert.Equal(ModderId, clone.AuthorId);
            Assert.NotNull(clone.TranslationGroupId);

            Module reloadedSource = await _db.Modules.SingleAsync(m => m.Id == source.Id);
            Assert.Equal(clone.TranslationGroupId, reloadedSource.TranslationGroupId);

            // Leçons + blocs clonés (Draft, langue cible).
            Lesson lesson = Assert.Single(clone.Lessons);
            Assert.Equal(ContentStatus.Draft, lesson.Status);
            Assert.Equal("en", lesson.Language);
            ContentBlock block = Assert.Single(lesson.ContentBlocks, b => b.ImagesJson != null);

            // URL réécrite vers le dossier de l'auteur, fichier physiquement copié.
            Assert.DoesNotContain("lesson-media", block.ImagesJson);
            Assert.Contains($"uploads/users/{ModderId}/lesson/", block.ImagesJson!);
        }

        [Fact]
        public async Task Translate_MissingMediaFile_KeepsOriginalUrl()
        {
            // Référence un média ABSENT du disque : la copie n'invente rien, l'URL d'origine reste.
            string imagesJson = "[{\"url\":\"uploads/lesson-media/fantome.png\",\"alt\":\"x\"}]";
            Module source = SeedModule("sans-fichier", "fr", imagesJson: imagesJson);

            ServiceResult<string> res = await _svc.TranslateModuleAsync(ModderId, Roles.Moddeur, source.Id, "en");

            Assert.True(res.Success, res.Message);
            Module clone = await _db.Modules
                .Include(m => m.Lessons).ThenInclude(l => l.ContentBlocks)
                .SingleAsync(m => m.Slug == res.Data);
            ContentBlock block = Assert.Single(clone.Lessons.Single().ContentBlocks, b => b.ImagesJson != null);
            Assert.Contains("uploads/lesson-media/fantome.png", block.ImagesJson);
        }

        // ===================================== Helpers =====================================

        private async Task AssertImportFails(ModuleExport export, string messageFragment)
        {
            ServiceResult<ImportReport> res = await _svc.ImportAsync(
                ModderId, Roles.Moddeur, new MemoryStream(JsonOf(export)), "x.json", "upsert");

            Assert.False(res.Success);
            Assert.Contains(messageFragment, res.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, await _db.Modules.CountAsync());
        }

        private static ModuleExport ExportWith(params ModuleNode[] nodes) =>
            new("2.0", new ExportMetadata(DateTime.UtcNow, null, null), nodes);

        private static ModuleNode ValidModuleNode(string slug) =>
            new(slug, "Titre", null, 0, "Draft", "fr", null, new[] { ValidLessonNode("l") });

        private static LessonNode ValidLessonNode(string slug) =>
            new(slug, "Leçon", null, "", 0, "Draft", null, null, null,
                new[] { new BlockNode("Markdown", 0, Markdown: "x") }, "fr");

        private static byte[] JsonOf(ModuleExport export)
        {
            var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(export, opts));
        }

        private static byte[] ZipOf(params (string name, byte[] content)[] entries)
        {
            using var ms = new MemoryStream();
            using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                foreach ((string name, byte[] content) in entries)
                {
                    ZipArchiveEntry e = archive.CreateEntry(name);
                    using Stream s = e.Open();
                    s.Write(content, 0, content.Length);
                }
            }
            return ms.ToArray();
        }

        private static ModuleExport ReadModuleJson(byte[] zipBytes)
        {
            using var archive = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
            ZipArchiveEntry entry = archive.GetEntry("module.json")!;
            using Stream s = entry.Open();
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return JsonSerializer.Deserialize<ModuleExport>(s, opts)!;
        }

        private byte[] ValidJson() => JsonOf(ExportWith(ValidModuleNode("ok")));

        private void WriteWebRootFile(string relative, byte[] content)
        {
            string full = Path.Combine(_webRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, content);
        }

        private Module SeedModule(string slug, string lang, Guid? group = null, string? imagesJson = null)
        {
            Module module = new()
            {
                Slug = slug,
                Title = $"Module {slug}",
                Summary = "résumé",
                Order = 0,
                Status = ContentStatus.Draft,
                Language = lang,
                TranslationGroupId = group,
                AuthorId = ModderId,
                CreatedAt = DateTime.UtcNow,
                Lessons = new List<Lesson>
                {
                    new()
                    {
                        Slug = $"{slug}-intro", Title = "Intro", BodyMarkdown = "", Order = 0, Language = lang,
                        Status = ContentStatus.Published, AuthorId = ModderId, CreatedAt = DateTime.UtcNow,
                        ContentBlocks = new List<ContentBlock>
                        {
                            new() { Order = 0, Type = ContentBlockType.Markdown, Markdown = "# T" },
                            new() { Order = 1, Type = ContentBlockType.Image, ImagesJson = imagesJson }
                        }
                    }
                }
            };
            _db.Modules.Add(module);
            _db.SaveChanges();
            return module;
        }

        /// <summary>PNG 1x1 valide (signature reconnue par FileUploadService).</summary>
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
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; }
            public string EnvironmentName { get; set; } = "Development";
        }
    }
}
