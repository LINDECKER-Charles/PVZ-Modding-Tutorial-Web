using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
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
            _service = new ImageProcessingService(env, NullLogger<ImageProcessingService>.Instance);
            _uploads = new FileUploadService(env);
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

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch { /* best-effort */ }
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
