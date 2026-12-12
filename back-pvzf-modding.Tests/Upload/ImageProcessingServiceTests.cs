using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Tests.TestDoubles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// Tests d'intégration légers d'<see cref="ImageProcessingService"/> : génération réelle des
    /// dérivés WebP via ImageSharp dans un wwwroot temporaire, idempotence, repli résilient, et
    /// nettoyage des dérivés via <see cref="FileUploadService.DeleteWithDerivativesAsync"/>.
    /// La logique pure de nommage/srcset est testée en isolation (pas d'I/O).
    /// </summary>
    public sealed class ImageProcessingServiceTests : IDisposable
    {
        private readonly string _root;
        private readonly ImageProcessingService _service;
        private readonly FileUploadService _uploads;

        public ImageProcessingServiceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "pvzf-img-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            var env = new FakeEnv(_root);
            _service = new ImageProcessingService(env, NullLogger<ImageProcessingService>.Instance, new ImageDecodeGuard());
            _uploads = new FileUploadService(env, new ImageDecodeGuard());
        }

        private string WriteOriginal(string relative, int width, int height)
        {
            string full = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            using var image = new Image<Rgba32>(width, height);
            image.SaveAsPng(full);
            return relative;
        }

        [Fact]
        public async Task GenerateDerivatives_CreatesFullSizeAndApplicableVariants()
        {
            // 1000px de large : variantes 480 et 960 générées, PAS 1440 (no upscale).
            string guid = Guid.NewGuid().ToString();
            string relative = WriteOriginal($"uploads/forum-media/{guid}.png", 1000, 500);

            ImageDerivativesResult result = await _service.GenerateDerivativesAsync(relative);

            Assert.Equal($"uploads/forum-media/{guid}.webp", result.PrimaryUrl);
            Assert.Equal(1000, result.Width);
            Assert.Equal(500, result.Height);

            Assert.True(File.Exists(Path.Combine(_root, "uploads", "forum-media", $"{guid}.webp")));
            Assert.True(File.Exists(Path.Combine(_root, "uploads", "forum-media", $"{guid}.480.webp")));
            Assert.True(File.Exists(Path.Combine(_root, "uploads", "forum-media", $"{guid}.960.webp")));
            Assert.False(File.Exists(Path.Combine(_root, "uploads", "forum-media", $"{guid}.1440.webp")));

            // srcset : variantes croissantes puis pleine taille à la largeur source.
            Assert.Equal(
                $"uploads/forum-media/{guid}.480.webp 480w, " +
                $"uploads/forum-media/{guid}.960.webp 960w, " +
                $"uploads/forum-media/{guid}.webp 1000w",
                result.Srcset);
        }

        [Fact]
        public async Task GenerateDerivatives_SmallImage_OnlyFullSize_NoVariants()
        {
            string guid = Guid.NewGuid().ToString();
            string relative = WriteOriginal($"uploads/forum-media/{guid}.png", 300, 200);

            ImageDerivativesResult result = await _service.GenerateDerivativesAsync(relative);

            Assert.True(File.Exists(Path.Combine(_root, "uploads", "forum-media", $"{guid}.webp")));
            Assert.False(File.Exists(Path.Combine(_root, "uploads", "forum-media", $"{guid}.480.webp")));
            Assert.Equal($"uploads/forum-media/{guid}.webp 300w", result.Srcset);
        }

        [Fact]
        public async Task GenerateDerivatives_MissingFile_FallsBackToOriginal()
        {
            string relative = "uploads/forum-media/does-not-exist.png";

            ImageDerivativesResult result = await _service.GenerateDerivativesAsync(relative);

            Assert.Equal(relative, result.PrimaryUrl);
            Assert.Equal(string.Empty, result.Srcset);
            Assert.Equal(0, result.Width);
        }

        [Fact]
        public async Task DeleteWithDerivatives_RemovesOriginalAndAllWebpDerivatives()
        {
            string guid = Guid.NewGuid().ToString();
            string relative = WriteOriginal($"uploads/forum-media/{guid}.png", 1000, 500);
            await _service.GenerateDerivativesAsync(relative);

            string dir = Path.Combine(_root, "uploads", "forum-media");
            // Fichier voisin partageant un préfixe : NE doit PAS être supprimé.
            string sibling = Path.Combine(dir, $"{guid}-other.webp");
            File.WriteAllText(sibling, "x");

            await _uploads.DeleteWithDerivativesAsync(relative);

            Assert.False(File.Exists(Path.Combine(dir, $"{guid}.png")));
            Assert.False(File.Exists(Path.Combine(dir, $"{guid}.webp")));
            Assert.False(File.Exists(Path.Combine(dir, $"{guid}.480.webp")));
            Assert.False(File.Exists(Path.Combine(dir, $"{guid}.960.webp")));
            Assert.True(File.Exists(sibling)); // préfixe non-dérivé préservé
        }

        [Fact]
        public async Task GenerateDerivatives_IsIdempotent()
        {
            string guid = Guid.NewGuid().ToString();
            string relative = WriteOriginal($"uploads/forum-media/{guid}.png", 1000, 500);

            await _service.GenerateDerivativesAsync(relative);
            string webp = Path.Combine(_root, "uploads", "forum-media", $"{guid}.webp");
            DateTime firstWrite = File.GetLastWriteTimeUtc(webp);

            await _service.GenerateDerivativesAsync(relative); // ne doit pas réécrire
            Assert.Equal(firstWrite, File.GetLastWriteTimeUtc(webp));
        }

        [Fact]
        public async Task GenerateDerivatives_DeletesRawOriginal_AfterSuccess()
        {
            // Cas nominal PP2-I1 : l'original brut (.png) ne doit plus subsister une fois le WebP
            // pleine taille produit ; seuls les WebP restent.
            string guid = Guid.NewGuid().ToString();
            string relative = WriteOriginal($"uploads/forum-media/{guid}.png", 800, 400);
            string originalFull = Path.Combine(_root, "uploads", "forum-media", $"{guid}.png");

            ImageDerivativesResult result = await _service.GenerateDerivativesAsync(relative);

            Assert.Equal($"uploads/forum-media/{guid}.webp", result.PrimaryUrl);
            Assert.True(File.Exists(Path.Combine(_root, "uploads", "forum-media", $"{guid}.webp")));
            Assert.False(File.Exists(originalFull)); // original brut supprimé
        }

        [Fact]
        public async Task GenerateDerivatives_KeepsOriginal_WhenAlreadyWebp()
        {
            // Original déjà au format cible : la pleine taille EST l'upload, ne pas la supprimer.
            string guid = Guid.NewGuid().ToString();
            string full = Path.Combine(_root, "uploads", "forum-media", $"{guid}.webp");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            using (var image = new Image<Rgba32>(600, 300))
                await image.SaveAsWebpAsync(full);

            ImageDerivativesResult result =
                await _service.GenerateDerivativesAsync($"uploads/forum-media/{guid}.webp");

            Assert.Equal($"uploads/forum-media/{guid}.webp", result.PrimaryUrl);
            Assert.True(File.Exists(full)); // image servie préservée
        }

        [Fact]
        public async Task GenerateDerivatives_KeepsOriginal_WhenGif()
        {
            // GIF : conserver l'original pour ne pas risquer de casser une animation (choix de lot).
            string guid = Guid.NewGuid().ToString();
            string full = Path.Combine(_root, "uploads", "forum-media", $"{guid}.gif");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            using (var image = new Image<Rgba32>(600, 300))
                await image.SaveAsGifAsync(full);

            await _service.GenerateDerivativesAsync($"uploads/forum-media/{guid}.gif");

            Assert.True(File.Exists(full)); // .gif original conservé
            Assert.True(File.Exists(Path.Combine(_root, "uploads", "forum-media", $"{guid}.webp")));
        }

        [Fact]
        public async Task GenerateDerivatives_AnimatedGif_IsServedAsUploaded()
        {
            // L'encodeur WebP est statique : un dérivé ne garderait que la première image. Le GIF
            // animé reste donc l'URL servie, sans srcset (les variantes seraient figées elles aussi).
            string guid = Guid.NewGuid().ToString();
            string relative = $"uploads/forum-media/{guid}.gif";
            string full = Path.Combine(_root, "uploads", "forum-media", $"{guid}.gif");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            using (var image = new Image<Rgba32>(1200, 300, new Rgba32(255, 0, 0)))
            {
                image.Frames.AddFrame(new Image<Rgba32>(1200, 300, new Rgba32(0, 0, 255)).Frames.RootFrame);
                await image.SaveAsGifAsync(full);
            }

            ImageDerivativesResult result = await _service.GenerateDerivativesAsync(relative);

            Assert.Equal(relative, result.PrimaryUrl);
            Assert.Equal(string.Empty, result.Srcset);
            Assert.Equal((1200, 300), (result.Width, result.Height));
            Assert.True(File.Exists(full));
            Assert.Empty(Directory.EnumerateFiles(Path.GetDirectoryName(full)!, $"{guid}*.webp"));
        }

        [Fact]
        public async Task GenerateDerivatives_AnimatedWebp_GetsNoStaticVariants()
        {
            string guid = Guid.NewGuid().ToString();
            string relative = $"uploads/forum-media/{guid}.webp";
            string full = Path.Combine(_root, "uploads", "forum-media", $"{guid}.webp");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            using (var image = new Image<Rgba32>(1200, 300, new Rgba32(255, 0, 0)))
            {
                image.Frames.AddFrame(new Image<Rgba32>(1200, 300, new Rgba32(0, 0, 255)).Frames.RootFrame);
                await image.SaveAsWebpAsync(full);
            }
            Assert.Equal(2, (await Image.IdentifyAsync(full)).FrameMetadataCollection.Count);

            ImageDerivativesResult result = await _service.GenerateDerivativesAsync(relative);

            Assert.Equal((relative, string.Empty), (result.PrimaryUrl, result.Srcset));
            Assert.Equal(new[] { full }, Directory.EnumerateFiles(Path.GetDirectoryName(full)!, $"{guid}*.webp"));
        }

        [Theory]
        [InlineData("uploads/forum-media/abc.png", "uploads/forum-media")]
        [InlineData("abc.png", "")]
        public void GetDirectory_ExtractsRelativeFolder(string path, string expected)
            => Assert.Equal(expected, ImageProcessingService.GetDirectory(path));

        [Fact]
        public void BuildSrcset_OrdersVariantsThenFullSize()
        {
            var variants = new List<(int, string)>
            {
                (960, "g.960.webp"),
                (480, "g.480.webp")
            };
            string srcset = ImageProcessingService.BuildSrcset("uploads/x", variants, "g.webp", 1200);
            Assert.Equal(
                "uploads/x/g.480.webp 480w, uploads/x/g.960.webp 960w, uploads/x/g.webp 1200w",
                srcset);
        }

        [Fact]
        public void NamingHelpers_AreDeterministic()
        {
            Assert.Equal("g.webp", ImageProcessingService.FullSizeName("g"));
            Assert.Equal("g.480.webp", ImageProcessingService.VariantName("g", 480));
        }

        // --- Dérivés à la demande (GetOrCreateVariantAsync, cf. FIX-12 P2-Lighthouse-1) ---

        private string VariantFullPath(string relativeVariant) =>
            Path.Combine(_root, relativeVariant.Replace('/', Path.DirectorySeparatorChar));

        [Fact]
        public async Task GetOrCreateVariant_LegacyPng_GeneratesBoundedWebpThumbnail()
        {
            // Avatar historique : original brut .png jamais passé par le pipeline d'upload.
            string relative = WriteOriginal("uploads/users/9/avatar/9_pdp.png", 1000, 500);

            string? variant = await _service.GetOrCreateVariantAsync(relative, 128);

            Assert.Equal("uploads/users/9/avatar/9_pdp.128.webp", variant);
            string full = VariantFullPath(variant!);
            Assert.True(File.Exists(full));
            Assert.IsType<WebpFormat>(Image.DetectFormat(full)); // encodé WebP, pas un simple renommage

            ImageInfo info = Image.Identify(full);
            Assert.Equal(128, info.Width);  // côté long borné à 128
            Assert.Equal(64, info.Height);  // ratio préservé
        }

        [Fact]
        public async Task GetOrCreateVariant_CacheHit_DoesNotReencode()
        {
            string relative = WriteOriginal("uploads/users/9/avatar/9_pdp.png", 1000, 500);

            string? first = await _service.GetOrCreateVariantAsync(relative, 128);
            string full = VariantFullPath(first!);
            DateTime firstWrite = File.GetLastWriteTimeUtc(full);

            string? second = await _service.GetOrCreateVariantAsync(relative, 128);

            Assert.Equal(first, second);
            Assert.Equal(firstWrite, File.GetLastWriteTimeUtc(full)); // pas de réécriture
        }

        [Fact]
        public async Task GetOrCreateVariant_Regenerates_WhenOriginalIsNewer()
        {
            string relative = WriteOriginal("uploads/users/9/avatar/9_pdp.png", 1000, 500);
            string? variant = await _service.GetOrCreateVariantAsync(relative, 128);
            string variantFull = VariantFullPath(variant!);

            // Simule un original remplacé APRÈS la génération du dérivé (dimensions différentes
            // + mtime strictement plus récent que le dérivé).
            WriteOriginal("uploads/users/9/avatar/9_pdp.png", 600, 600);
            string originalFull = Path.Combine(_root, "uploads", "users", "9", "avatar", "9_pdp.png");
            File.SetLastWriteTimeUtc(originalFull, File.GetLastWriteTimeUtc(variantFull).AddSeconds(2));

            string? regenerated = await _service.GetOrCreateVariantAsync(relative, 128);

            Assert.Equal(variant, regenerated);
            ImageInfo info = Image.Identify(variantFull);
            Assert.Equal(128, info.Width);
            Assert.Equal(128, info.Height); // reflète le NOUVEL original (600x600), pas l'ancien
        }

        [Fact]
        public async Task GetOrCreateVariant_MissingOriginal_ReturnsNull()
        {
            Assert.Null(await _service.GetOrCreateVariantAsync("uploads/users/9/avatar/missing.png", 128));
        }

        [Fact]
        public async Task GetOrCreateVariant_CorruptOriginal_ReturnsNull()
        {
            // Fichier .png au contenu non décodable : repli null (l'appelant sert l'original).
            string full = Path.Combine(_root, "uploads", "users", "9", "avatar", "broken_pdp.png");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, "definitely not an image");

            Assert.Null(await _service.GetOrCreateVariantAsync("uploads/users/9/avatar/broken_pdp.png", 128));
            Assert.False(File.Exists(Path.Combine(_root, "uploads", "users", "9", "avatar", "broken_pdp.128.webp")));
        }

        [Fact]
        public async Task GetOrCreateVariant_SmallWebpOriginal_IsServedAsIs_NoUpscale()
        {
            // WebP qui tient déjà dans la cible : aucun dérivé créé, l'original est renvoyé.
            string full = Path.Combine(_root, "uploads", "users", "9", "avatar", "9_pdp.webp");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            using (var image = new Image<Rgba32>(100, 80))
                await image.SaveAsWebpAsync(full);

            string? result = await _service.GetOrCreateVariantAsync("uploads/users/9/avatar/9_pdp.webp", 128);

            Assert.Equal("uploads/users/9/avatar/9_pdp.webp", result);
            Assert.False(File.Exists(Path.Combine(_root, "uploads", "users", "9", "avatar", "9_pdp.128.webp")));
        }

        [Fact]
        public async Task GetOrCreateVariant_SmallNonWebpOriginal_TranscodesWithoutUpscale()
        {
            // PNG plus petit que la cible : transcodage WebP (poids/format) mais PAS d'upscale.
            string relative = WriteOriginal("uploads/users/9/avatar/9_pdp.png", 100, 80);

            string? variant = await _service.GetOrCreateVariantAsync(relative, 128);

            Assert.Equal("uploads/users/9/avatar/9_pdp.128.webp", variant);
            ImageInfo info = Image.Identify(VariantFullPath(variant!));
            Assert.Equal(100, info.Width);
            Assert.Equal(80, info.Height);
        }

        [Fact]
        public async Task GetOrCreateVariant_PathTraversal_ReturnsNull()
        {
            Assert.Null(await _service.GetOrCreateVariantAsync("../outside.png", 128));
        }

        [Theory]
        [InlineData("", 128)]
        [InlineData("  ", 128)]
        [InlineData("uploads/a.png", 0)]
        [InlineData("uploads/a.png", -1)]
        public async Task GetOrCreateVariant_InvalidArguments_ReturnsNull(string path, int dimension)
        {
            Assert.Null(await _service.GetOrCreateVariantAsync(path, dimension));
        }

        [Fact]
        public async Task GetOrCreateVariant_ConcurrentRequests_ProduceSingleValidDerivative()
        {
            string relative = WriteOriginal("uploads/users/9/avatar/9_pdp.png", 1000, 500);

            string?[] results = await Task.WhenAll(
                Enumerable.Range(0, 8).Select(_ => _service.GetOrCreateVariantAsync(relative, 128)));

            Assert.All(results, r => Assert.Equal("uploads/users/9/avatar/9_pdp.128.webp", r));

            // Le fichier final est complet et décodable (écriture atomique temp + move).
            string full = VariantFullPath(results[0]!);
            ImageInfo info = Image.Identify(full);
            Assert.Equal(128, info.Width);

            // Aucun fichier temporaire orphelin.
            Assert.Empty(Directory.EnumerateFiles(Path.GetDirectoryName(full)!, "*.tmp"));
        }

        [Fact]
        public async Task DeleteWithDerivatives_AlsoRemovesOnDemandVariants()
        {
            // Le nommage <base>.<w>.webp des dérivés à la demande est volontairement identique à
            // celui des dérivés d'upload : le nettoyage existant les couvre sans modification.
            string relative = WriteOriginal("uploads/users/9/avatar/9_pdp.png", 1000, 500);
            await _service.GetOrCreateVariantAsync(relative, 128);

            await _uploads.DeleteWithDerivativesAsync(relative);

            string dir = Path.Combine(_root, "uploads", "users", "9", "avatar");
            Assert.False(File.Exists(Path.Combine(dir, "9_pdp.png")));
            Assert.False(File.Exists(Path.Combine(dir, "9_pdp.128.webp")));
        }

        // --- Budget de décodage (bombe de décompression) ---

        [Fact]
        public async Task GenerateDerivatives_DecompressionBomb_IsRefusedBeforeDecoding()
        {
            // En-tête PNG annonçant 30 000 × 30 000 px (3,6 Go en Rgba32) pour quelques octets.
            string guid = Guid.NewGuid().ToString();
            string relative = $"uploads/forum-media/{guid}.png";
            string full = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllBytesAsync(full, TestImages.PngHeaderOnly(30_000, 30_000));
            CapturingLogger logger = new();
            ImageProcessingService service = new(new FakeEnv(_root), logger, new ImageDecodeGuard());

            ImageDerivativesResult result = await service.GenerateDerivativesAsync(relative);

            Assert.Equal(relative, result.PrimaryUrl);
            Assert.Equal(0, result.Width);
            Assert.IsType<InvalidDataException>(Assert.Single(logger.Exceptions));
            Assert.Empty(Directory.EnumerateFiles(Path.GetDirectoryName(full)!, "*.webp"));
        }

        [Fact]
        public async Task GenerateDerivatives_OverBudget_FallsBackToTheOriginal()
        {
            string relative = WriteOriginal($"uploads/forum-media/{Guid.NewGuid()}.png", 600, 300);
            ImageProcessingService service = new(
                new FakeEnv(_root), NullLogger<ImageProcessingService>.Instance, BudgetGuard(600 * 300 - 1));

            ImageDerivativesResult result = await service.GenerateDerivativesAsync(relative);

            Assert.Equal(relative, result.PrimaryUrl);
            Assert.True(File.Exists(Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar))));
        }

        [Fact]
        public async Task GetOrCreateVariant_OverBudget_ReturnsNull()
        {
            string relative = WriteOriginal("uploads/users/7/avatar/7_pdp.png", 600, 300);
            ImageProcessingService service = new(
                new FakeEnv(_root), NullLogger<ImageProcessingService>.Instance, BudgetGuard(1000));

            Assert.Null(await service.GetOrCreateVariantAsync(relative, 128));
        }

        private static ImageDecodeGuard BudgetGuard(long maxDecodedPixels) =>
            new(maxDecodedPixels, ImageDecodeGuard.DefaultMaxConcurrentDecodes);

        // --- Métadonnées privées : jamais recopiées dans un dérivé ---

        private const string Sentinel = "PVZF-SENTINEL-GPS-51c2";

        private string WriteOriginalBytes(string relative, byte[] bytes)
        {
            string full = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
            return relative;
        }

        private async Task AssertNoPrivateMetadataAsync(string relative)
        {
            string full = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
            Assert.False(TestImages.ContainsText(await File.ReadAllBytesAsync(full), Sentinel), relative);
            ImageInfo info = await Image.IdentifyAsync(full);
            Assert.Null(info.Metadata.ExifProfile);
            Assert.Null(info.Metadata.XmpProfile);
        }

        [Fact]
        public async Task GenerateDerivatives_FromAnOriginalWithGps_WritesNoMetadata_AndAppliesOrientation()
        {
            // Original antérieur au nettoyage à l'envoi : EXIF/GPS/XMP présents, orientation 6.
            string guid = Guid.NewGuid().ToString();
            string relative = WriteOriginalBytes($"uploads/lesson-media/{guid}.jpg",
                TestImages.WithPrivateMetadata(".jpg", Sentinel, width: 600, height: 500, orientation: 6));

            ImageDerivativesResult result = await _service.GenerateDerivativesAsync(relative);

            Assert.Equal($"uploads/lesson-media/{guid}.webp", result.PrimaryUrl);
            Assert.Equal((500, 600), (result.Width, result.Height));
            await AssertNoPrivateMetadataAsync(result.PrimaryUrl);
            await AssertNoPrivateMetadataAsync($"uploads/lesson-media/{guid}.480.webp");
        }

        [Fact]
        public async Task GetOrCreateVariant_FromAnAvatarWithGps_WritesNoMetadata()
        {
            string relative = WriteOriginalBytes("uploads/users/12/avatar/12_pdp.png",
                TestImages.WithPrivateMetadata(".png", Sentinel, width: 300, height: 300));

            string? variant = await _service.GetOrCreateVariantAsync(relative, 128);

            Assert.Equal("uploads/users/12/avatar/12_pdp.128.webp", variant);
            await AssertNoPrivateMetadataAsync(variant!);
        }

        private sealed class CapturingLogger : ILogger<ImageProcessingService>
        {
            public List<Exception> Exceptions { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (exception != null)
                    Exceptions.Add(exception);
            }
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch { /* best-effort */ }
        }
    }
}
