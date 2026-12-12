using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Tests.TestDoubles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Gif;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// Tests d'<see cref="FileUploadService"/> dans un wwwroot temporaire : validation taille /
    /// extension / signature binaire (magic number) / cross-check MIME, budget de décodage et retrait
    /// des métadonnées des images, écriture du fichier, et garde-fou anti path-traversal de
    /// <c>DeleteAsync</c> / <c>DeleteWithDerivativesAsync</c>.
    /// </summary>
    public sealed class FileUploadServiceTests : IDisposable
    {
        private const string Sentinel = "PVZF-SENTINEL-GPS-7f3a";

        private readonly string _root;
        private readonly FileUploadService _service;

        public FileUploadServiceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "pvzf-upload-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _service = new FileUploadService(new FakeEnv(_root), new ImageDecodeGuard());
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch { /* best-effort */ }
        }

        private static IFormFile FileFrom(byte[] content, string fileName, string contentType)
        {
            MemoryStream ms = new(content);
            return new FormFile(ms, 0, content.Length, "file", fileName) { Headers = new HeaderDictionary(), ContentType = contentType };
        }

        private static byte[] Png() => TestImages.Encode(".png");

        private string FullPath(string relative) => Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));

        private IEnumerable<string> StoredFiles() =>
            Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories);

        [Fact]
        public async Task Upload_ValidPng_WritesFile_AndReturnsRelativePath()
        {
            IFormFile file = FileFrom(Png(), "a.png", "image/png");

            string path = await _service.UploadAsync(file, "uploads/forum-media", new[] { ".png" }, 1024);

            Assert.StartsWith("uploads/forum-media/", path);
            Assert.True(File.Exists(Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar))));
        }

        [Fact]
        public async Task Upload_UsesProvidedFileName()
        {
            IFormFile file = FileFrom(Png(), "x.png", "image/png");

            string path = await _service.UploadAsync(file, "uploads/x", new[] { ".png" }, 1024, "fixed.png");

            Assert.Equal("uploads/x/fixed.png", path);
        }

        [Fact]
        public async Task Upload_EmptyFile_Throws()
        {
            IFormFile file = FileFrom(Array.Empty<byte>(), "a.png", "image/png");
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.UploadAsync(file, "uploads/x", new[] { ".png" }, 1024));
        }

        [Fact]
        public async Task Upload_TooLarge_Throws()
        {
            IFormFile file = FileFrom(Png(), "a.png", "image/png");
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.UploadAsync(file, "uploads/x", new[] { ".png" }, maxSizeBytes: 4));
        }

        [Fact]
        public async Task Upload_NoExtension_Throws()
        {
            IFormFile file = FileFrom(Png(), "noext", "image/png");
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.UploadAsync(file, "uploads/x", new[] { ".png" }, 1024));
        }

        [Fact]
        public async Task Upload_DisallowedExtension_Throws()
        {
            IFormFile file = FileFrom(Png(), "a.png", "image/png");
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.UploadAsync(file, "uploads/x", new[] { ".jpg" }, 1024));
        }

        [Fact]
        public async Task Upload_SignatureMismatch_Throws()
        {
            // Extension .png mais contenu JPEG : la signature binaire ne matche pas.
            IFormFile file = FileFrom(TestImages.Encode(".jpg"), "a.png", "image/png");

            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.UploadAsync(file, "uploads/x", new[] { ".png" }, 1024));
        }

        [Fact]
        public async Task Upload_AnnouncedMimeMismatch_Throws()
        {
            // Signature PNG valide mais ContentType annoncé incohérent.
            IFormFile file = FileFrom(Png(), "a.png", "image/jpeg");
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.UploadAsync(file, "uploads/x", new[] { ".png" }, 1024));
        }

        [Fact]
        public async Task Upload_Webp_RequiresRiffAndWebpMarkers()
        {
            IFormFile file = FileFrom(TestImages.Encode(".webp"), "a.webp", "image/webp");

            string path = await _service.UploadAsync(file, "uploads/x", new[] { ".webp" }, 1024);
            Assert.EndsWith(".webp", path);
        }

        // --- Bombe de décompression et contenu illisible : refusés avant toute écriture ---

        [Fact]
        public async Task Upload_DecompressionBomb_IsRefused_AndNothingIsStored()
        {
            // En-tête PNG annonçant 60 000 × 60 000 px (14 Go en Rgba32) pour une centaine d'octets.
            IFormFile file = FileFrom(TestImages.PngHeaderOnly(60_000, 60_000), "bomb.png", "image/png");

            ArgumentException error = await Assert.ThrowsAsync<ArgumentException>(
                () => _service.UploadAsync(file, "uploads/forum-media", new[] { ".png" }, 1024));

            Assert.Contains("trop grande", error.Message);
            Assert.Empty(StoredFiles());
        }

        [Fact]
        public async Task Upload_SignatureWithUnreadableBody_IsRefused_AndNothingIsStored()
        {
            byte[] fake = new byte[64];
            TestImages.Encode(".png").AsSpan(0, 8).CopyTo(fake);
            IFormFile file = FileFrom(fake, "a.png", "image/png");

            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.UploadAsync(file, "uploads/forum-media", new[] { ".png" }, 1024));

            Assert.Empty(StoredFiles());
        }

        // --- Métadonnées privées (EXIF/GPS, XMP, IPTC, textes PNG, commentaires GIF) ---

        public static TheoryData<string> ImageFormats() => new(TestImages.Extensions);

        [Theory]
        [MemberData(nameof(ImageFormats))]
        public async Task Upload_StripsPrivateMetadata_FromTheStoredImage(string extension)
        {
            byte[] original = TestImages.WithPrivateMetadata(extension, Sentinel);
            Assert.True(TestImages.ContainsText(original, Sentinel), "fixture sans métadonnée à retirer");
            IFormFile file = FileFrom(original, "photo" + extension, TestImages.MimeFor(extension));

            string path = await _service.UploadAsync(file, "uploads/forum-media", new[] { extension }, 1024 * 1024);

            string stored = Assert.Single(StoredFiles());
            Assert.Equal(FullPath(path), stored);
            Assert.False(TestImages.ContainsText(await File.ReadAllBytesAsync(stored), Sentinel));
            ImageInfo info = await Image.IdentifyAsync(stored);
            Assert.Null(info.Metadata.ExifProfile);
            Assert.Null(info.Metadata.XmpProfile);
            Assert.Null(info.Metadata.IptcProfile);
        }

        [Fact]
        public async Task Upload_AppliesExifOrientation_BeforeDroppingIt()
        {
            // Orientation 6 = rotation de 90° : une photo 40 × 20 s'affiche 20 × 40.
            byte[] original = TestImages.WithPrivateMetadata(".jpg", Sentinel, width: 40, height: 20, orientation: 6);
            IFormFile file = FileFrom(original, "photo.jpg", "image/jpeg");

            string path = await _service.UploadAsync(file, "uploads/forum-media", new[] { ".jpg" }, 1024 * 1024);

            ImageInfo info = await Image.IdentifyAsync(FullPath(path));
            Assert.Equal((20, 40), (info.Width, info.Height));
            Assert.Null(info.Metadata.ExifProfile);
        }

        [Fact]
        public async Task Upload_AnimatedGif_KeepsItsFrames_WithoutComment()
        {
            IFormFile file = FileFrom(TestImages.AnimatedGif(frames: 3, comment: Sentinel), "anim.gif", "image/gif");

            string path = await _service.UploadAsync(file, "uploads/forum-media", new[] { ".gif" }, 1024 * 1024);

            using Image stored = await Image.LoadAsync(FullPath(path));
            Assert.Equal(3, stored.Frames.Count);
            Assert.Empty(stored.Metadata.GetGifMetadata().Comments);
        }

        [Fact]
        public async Task Upload_ImageWithoutMetadata_IsStoredByteForByte()
        {
            byte[] original = TestImages.Encode(".jpg", 32, 32);
            IFormFile file = FileFrom(original, "clean.jpg", "image/jpeg");

            string path = await _service.UploadAsync(file, "uploads/forum-media", new[] { ".jpg" }, 1024 * 1024);

            Assert.Equal(original, await File.ReadAllBytesAsync(FullPath(path)));
        }

        [Fact]
        public async Task Upload_Reencoding_WaitsForAFreeDecodeSlot()
        {
            ImageDecodeGuard guard = new(ImageDecodeGuard.DefaultMaxDecodedPixels, maxConcurrentDecodes: 1);
            FileUploadService service = new(new FakeEnv(_root), guard);
            TaskCompletionSource busy = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task holder = guard.RunAsync(() => busy.Task);

            IFormFile file = FileFrom(TestImages.WithPrivateMetadata(".png", Sentinel), "photo.png", "image/png");
            Task<string> upload = service.UploadAsync(file, "uploads/forum-media", new[] { ".png" }, 1024 * 1024);

            await Task.WhenAny(upload, Task.Delay(200));
            Assert.False(upload.IsCompleted, "le réencodage n'a pas attendu le créneau occupé");
            Assert.Empty(StoredFiles());

            busy.SetResult();
            await holder;
            Assert.Equal(FullPath(await upload), Assert.Single(StoredFiles()));
        }

        [Fact]
        public async Task Delete_RemovesFile_UnderUploads()
        {
            string rel = await _service.UploadAsync(FileFrom(Png(), "a.png", "image/png"), "uploads/x", new[] { ".png" }, 1024);
            string full = Path.Combine(_root, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(full));

            await _service.DeleteAsync(rel);
            Assert.False(File.Exists(full));
        }

        [Fact]
        public async Task Delete_IsIdempotent_OnMissingFile()
        {
            await _service.DeleteAsync("uploads/x/ghost.png"); // ne jette pas
        }

        [Fact]
        public async Task Delete_RejectsPathTraversal_OutsideUploads()
        {
            // Cible un fichier hors wwwroot/uploads : doit être ignoré (no-op), fichier préservé.
            string outside = Path.Combine(_root, "secret.txt");
            File.WriteAllText(outside, "keep");

            await _service.DeleteAsync("../secret.txt");

            Assert.True(File.Exists(outside));
        }

        [Fact]
        public async Task DeleteWithDerivatives_RemovesOriginalAndWebpVariants_PreservesSiblings()
        {
            string dir = Path.Combine(_root, "uploads", "forum-media");
            Directory.CreateDirectory(dir);
            string guid = Guid.NewGuid().ToString();
            File.WriteAllText(Path.Combine(dir, $"{guid}.png"), "orig");
            File.WriteAllText(Path.Combine(dir, $"{guid}.webp"), "full");
            File.WriteAllText(Path.Combine(dir, $"{guid}.480.webp"), "v480");
            File.WriteAllText(Path.Combine(dir, $"{guid}-sibling.webp"), "keep"); // préfixe non-dérivé

            await _service.DeleteWithDerivativesAsync($"uploads/forum-media/{guid}.png");

            Assert.False(File.Exists(Path.Combine(dir, $"{guid}.png")));
            Assert.False(File.Exists(Path.Combine(dir, $"{guid}.webp")));
            Assert.False(File.Exists(Path.Combine(dir, $"{guid}.480.webp")));
            Assert.True(File.Exists(Path.Combine(dir, $"{guid}-sibling.webp")));
        }

        [Fact]
        public async Task MoveWithDerivatives_MovesOriginalRawAndWebpVariants_ReturnsNewPath()
        {
            string srcDir = Path.Combine(_root, "uploads", "forum-media");
            Directory.CreateDirectory(srcDir);
            string guid = Guid.NewGuid().ToString();
            File.WriteAllText(Path.Combine(srcDir, $"{guid}.png"), "raw");
            File.WriteAllText(Path.Combine(srcDir, $"{guid}.webp"), "full");
            File.WriteAllText(Path.Combine(srcDir, $"{guid}.480.webp"), "v480");
            File.WriteAllText(Path.Combine(srcDir, $"{guid}-sibling.webp"), "keep"); // préfixe non-dérivé

            string? newRel = await _service.MoveWithDerivativesAsync(
                $"uploads/forum-media/{guid}.webp", "uploads/users/9/forum");

            Assert.Equal($"uploads/users/9/forum/{guid}.webp", newRel);

            string destDir = Path.Combine(_root, "uploads", "users", "9", "forum");
            Assert.True(File.Exists(Path.Combine(destDir, $"{guid}.png")));        // brut déplacé
            Assert.True(File.Exists(Path.Combine(destDir, $"{guid}.webp")));       // pleine taille
            Assert.True(File.Exists(Path.Combine(destDir, $"{guid}.480.webp")));   // variante
            // Le frère non-dérivé n'est PAS emporté.
            Assert.True(File.Exists(Path.Combine(srcDir, $"{guid}-sibling.webp")));
            Assert.False(File.Exists(Path.Combine(srcDir, $"{guid}.webp")));
        }

        [Fact]
        public async Task MoveWithDerivatives_IsIdempotent_WhenAlreadyMoved()
        {
            string destDir = Path.Combine(_root, "uploads", "users", "9", "forum");
            Directory.CreateDirectory(destDir);
            string guid = Guid.NewGuid().ToString();
            File.WriteAllText(Path.Combine(destDir, $"{guid}.webp"), "full"); // déjà à destination

            // Source absente : retourne le nouveau chemin sans rien casser.
            string? newRel = await _service.MoveWithDerivativesAsync(
                $"uploads/forum-media/{guid}.webp", "uploads/users/9/forum");

            Assert.Equal($"uploads/users/9/forum/{guid}.webp", newRel);
            Assert.True(File.Exists(Path.Combine(destDir, $"{guid}.webp")));
        }

        [Fact]
        public async Task MoveWithDerivatives_MissingEverywhere_ReturnsNull()
        {
            string? newRel = await _service.MoveWithDerivativesAsync(
                "uploads/forum-media/ghost.webp", "uploads/users/9/forum");
            Assert.Null(newRel);
        }

        [Fact]
        public async Task MoveWithDerivatives_RejectsPathTraversal_OutsideUploads()
        {
            string outside = Path.Combine(_root, "secret.webp");
            File.WriteAllText(outside, "keep");

            string? newRel = await _service.MoveWithDerivativesAsync("../secret.webp", "uploads/users/9/forum");

            Assert.Null(newRel);
            Assert.True(File.Exists(outside)); // préservé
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
