using System.IO.Compression;
using System.Text;
using System.Text.Json;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Tests PURS du codec d'archive (sans DB ni disque) : lecture .zip/.json, anti path-traversal,
    /// compatibilité de schéma, normalisation legacy 1.x, validation stricte du payload et parsing
    /// d'enums. Les parcours de bout en bout (persistance, médias, rollback) restent couverts par
    /// <see cref="ModuleTransferServiceTests"/> et <see cref="ModuleTransferServiceErrorTests"/>.
    /// </summary>
    public sealed class ModuleArchiveCodecTests
    {
        // ===================================== Lecture .json =====================================

        [Fact]
        public async Task ReadArchive_CorruptJson_Throws()
        {
            TransferException ex = await ReadFailsAsync(Encoding.UTF8.GetBytes("{not-json"), "x.json");
            Assert.Contains("JSON invalide", ex.Message);
        }

        [Fact]
        public async Task ReadArchive_MissingSchemaVersion_Throws()
        {
            byte[] json = JsonOf(new ModuleExport(
                "", new ExportMetadata(DateTime.UtcNow, null, null), new[] { ValidModuleNode("x") }));

            TransferException ex = await ReadFailsAsync(json, "x.json");
            Assert.Contains("schemaVersion", ex.Message);
        }

        [Fact]
        public async Task ReadArchive_NoModules_Throws()
        {
            byte[] json = JsonOf(new ModuleExport(
                "2.0", new ExportMetadata(DateTime.UtcNow, null, null), Array.Empty<ModuleNode>()));

            TransferException ex = await ReadFailsAsync(json, "x.json");
            Assert.Contains("Aucun module", ex.Message);
        }

        [Fact]
        public async Task ReadArchive_ValidJson_ReturnsExportWithoutMedia()
        {
            byte[] json = JsonOf(ExportWith(ValidModuleNode("ok")));

            ParsedArchive parsed = await ModuleArchiveCodec.ReadArchiveAsync(new MemoryStream(json), "ok.json");

            Assert.Equal("2.0", parsed.Export.SchemaVersion);
            Assert.Single(parsed.Export.Modules);
            Assert.Empty(parsed.Media);
        }

        // ===================================== Lecture .zip =====================================

        [Fact]
        public async Task ReadArchive_ZipWithoutModuleJson_Throws()
        {
            byte[] zip = ZipOf(("media/a.png", new byte[] { 1, 2, 3 }));

            TransferException ex = await ReadFailsAsync(zip, "x.zip");
            Assert.Contains("module.json", ex.Message);
        }

        [Fact]
        public async Task ReadArchive_PathTraversalEntry_Throws()
        {
            byte[] zip = ZipOf(("../evil.png", new byte[] { 1 }));

            TransferException ex = await ReadFailsAsync(zip, "x.zip");
            Assert.Contains("sécurisée", ex.Message);
        }

        [Fact]
        public async Task ReadArchive_Zip_CollectsMediaAndIgnoresOtherEntries()
        {
            byte[] zip = ZipOf(
                ("module.json", JsonOf(ExportWith(ValidModuleNode("m")))),
                ("media/a.png", new byte[] { 1, 2 }),
                ("autre/ignoré.txt", new byte[] { 3 }));

            ParsedArchive parsed = await ModuleArchiveCodec.ReadArchiveAsync(new MemoryStream(zip), "m.zip");

            MediaEntry media = Assert.Single(parsed.Media);
            Assert.Equal("a.png", media.FileName);
            Assert.Equal(new byte[] { 1, 2 }, media.Content);
        }

        [Fact]
        public async Task ReadArchive_MediaBombOverTheCumulativeBudget_Throws()
        {
            // 17 × 8 Mo de zéros : chaque média respecte son plafond, le zip pèse quelques Ko,
            // mais le cumul décompressé dépasse le budget mémoire.
            byte[] media = new byte[ModuleArchiveCodec.MaxMediaBytes];
            int count = (int)(ModuleArchiveCodec.MaxTotalMediaBytes / media.Length) + 1;
            var entries = new List<(string, byte[])> { ("module.json", JsonOf(ExportWith(ValidModuleNode("m")))) };
            for (int i = 0; i < count; i++)
                entries.Add(($"media/{i}.png", media));
            byte[] zip = ZipOf(entries.ToArray());
            Assert.True(zip.Length < 1024 * 1024);

            TransferException ex = await ReadFailsAsync(zip, "bomb.zip");
            Assert.Contains("décompressés", ex.Message);
        }

        // ===================================== Compatibilité de schéma =====================================

        [Theory]
        [InlineData("2.0")]
        [InlineData("1.0")]
        public void EnsureCompatible_SupportedVersion_DoesNotThrow(string version)
        {
            ModuleArchiveCodec.EnsureCompatible(
                ExportWith(ValidModuleNode("m")) with { SchemaVersion = version });
        }

        [Fact]
        public void EnsureCompatible_UnknownVersion_Throws()
        {
            var ex = Assert.Throws<TransferException>(() => ModuleArchiveCodec.EnsureCompatible(
                ExportWith(ValidModuleNode("m")) with { SchemaVersion = "9.9" }));
            Assert.Contains("incompatible", ex.Message);
        }

        // ===================================== Normalisation legacy =====================================

        [Fact]
        public void NormalizeLegacy_V1_PropagatesModuleLanguageToLessons()
        {
            // Archive 1.x : leçon SANS langue propre -> hérite de la langue du module.
            ModuleNode node = ValidModuleNode("m") with
            {
                Lessons = new[] { ValidLessonNode("l") with { Language = null } }
            };
            ModuleExport export = ExportWith(node) with { SchemaVersion = "1.0" };

            ModuleExport normalized = ModuleArchiveCodec.NormalizeLegacy(export);

            Assert.Equal("fr", normalized.Modules[0].Lessons![0].Language);
        }

        [Fact]
        public void NormalizeLegacy_V2_ReturnsExportUnchanged()
        {
            ModuleExport export = ExportWith(ValidModuleNode("m"));
            Assert.Same(export, ModuleArchiveCodec.NormalizeLegacy(export));
        }

        // ===================================== Validation du payload =====================================

        [Fact]
        public void ValidatePayload_ValidExport_DoesNotThrow()
        {
            ModuleArchiveCodec.ValidatePayload(ExportWith(ValidModuleNode("ok")));
        }

        [Fact]
        public void ValidatePayload_ModuleWithoutSlug_Throws()
        {
            AssertValidationFails(ExportWith(ValidModuleNode(" ")), "slug");
        }

        [Fact]
        public void ValidatePayload_ModuleTitleTooLong_Throws()
        {
            ModuleNode node = ValidModuleNode("long") with { Title = new string('x', 151) };
            AssertValidationFails(ExportWith(node), "dépasse");
        }

        [Fact]
        public void ValidatePayload_LessonWithoutSlug_Throws()
        {
            ModuleNode node = ValidModuleNode("m") with { Lessons = new[] { ValidLessonNode(" ") } };
            AssertValidationFails(ExportWith(node), "leçon sans slug");
        }

        [Fact]
        public void ValidatePayload_LessonWithoutLanguage_Throws()
        {
            // En 2.0 (ou après normalisation 1.x), chaque leçon doit porter une langue.
            ModuleNode node = ValidModuleNode("m") with
            {
                Lessons = new[] { ValidLessonNode("l") with { Language = null } }
            };
            AssertValidationFails(ExportWith(node), "Langue de leçon");
        }

        [Fact]
        public void ValidatePayload_DifficultyOutOfBounds_Throws()
        {
            ModuleNode node = ValidModuleNode("m") with
            {
                Lessons = new[] { ValidLessonNode("l") with { Difficulty = 9 } }
            };
            AssertValidationFails(ExportWith(node), "difficulté");
        }

        [Fact]
        public void ValidatePayload_UnknownStatus_Throws()
        {
            ModuleNode node = ValidModuleNode("m") with { Status = "SuperSecret" };
            AssertValidationFails(ExportWith(node), "Statut inconnu");
        }

        [Fact]
        public void ValidatePayload_UnknownBlockType_Throws()
        {
            ModuleNode node = ValidModuleNode("m") with
            {
                Lessons = new[]
                {
                    ValidLessonNode("l") with { Blocks = new[] { new BlockNode("hologram", 0) } }
                }
            };
            AssertValidationFails(ExportWith(node), "Type de bloc inconnu");
        }

        [Fact]
        public void ValidatePayload_UnknownVideoProvider_Throws()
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
            AssertValidationFails(ExportWith(node), "vidéo");
        }

        [Fact]
        public void ValidatePayload_TooManyModules_Throws()
        {
            ModuleNode[] nodes = Enumerable.Range(0, 51)
                .Select(i => ValidModuleNode($"m-{i}"))
                .ToArray();
            AssertValidationFails(ExportWith(nodes), "Trop de modules");
        }

        // ===================================== Parsing d'enums =====================================

        [Fact]
        public void ParseStatus_IsCaseInsensitive()
        {
            Assert.Equal(ContentStatus.Draft, ModuleArchiveCodec.ParseStatus("draft"));
            Assert.Equal(ContentStatus.Published, ModuleArchiveCodec.ParseStatus("Published"));
        }

        [Fact]
        public void ParseBlockType_IsCaseInsensitive()
        {
            Assert.Equal(ContentBlockType.Markdown, ModuleArchiveCodec.ParseBlockType("markdown"));
            Assert.Equal(ContentBlockType.Compare, ModuleArchiveCodec.ParseBlockType("Compare"));
        }

        [Fact]
        public void ParseVideoProvider_EmptyOrNull_ReturnsNull()
        {
            Assert.Null(ModuleArchiveCodec.ParseVideoProvider(null));
            Assert.Null(ModuleArchiveCodec.ParseVideoProvider(""));
        }

        [Fact]
        public void ParseVideoProvider_KnownValue_Parses()
        {
            Assert.Equal(VideoProvider.Youtube, ModuleArchiveCodec.ParseVideoProvider("youtube"));
        }

        // ===================================== MIME =====================================

        [Theory]
        [InlineData(".png", "image/png")]
        [InlineData(".jpg", "image/jpeg")]
        [InlineData(".jpeg", "image/jpeg")]
        [InlineData(".webp", "image/webp")]
        [InlineData(".gif", "image/gif")]
        [InlineData(".bin", "application/octet-stream")]
        public void MimeFor_MapsExtensions(string ext, string expected)
        {
            Assert.Equal(expected, ModuleArchiveCodec.MimeFor(ext));
        }

        // ===================================== Helpers =====================================

        private static async Task<TransferException> ReadFailsAsync(byte[] bytes, string fileName) =>
            await Assert.ThrowsAsync<TransferException>(
                () => ModuleArchiveCodec.ReadArchiveAsync(new MemoryStream(bytes), fileName));

        private static void AssertValidationFails(ModuleExport export, string messageFragment)
        {
            var ex = Assert.Throws<TransferException>(() => ModuleArchiveCodec.ValidatePayload(export));
            Assert.Contains(messageFragment, ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        private static ModuleExport ExportWith(params ModuleNode[] nodes) =>
            new("2.0", new ExportMetadata(DateTime.UtcNow, null, null), nodes);

        private static ModuleNode ValidModuleNode(string slug) =>
            new(slug, "Titre", null, 0, "Draft", "fr", new[] { ValidLessonNode("l") });

        private static LessonNode ValidLessonNode(string slug) =>
            new(slug, "Leçon", null, "", 0, "Draft", null, null,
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
    }
}
