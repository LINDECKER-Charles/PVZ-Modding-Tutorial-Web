using System.Text;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// Tests d'<see cref="FileUploadService"/> dans un wwwroot temporaire : validation taille /
    /// extension / signature binaire (magic number) / cross-check MIME, écriture du fichier, et
    /// garde-fou anti path-traversal de <c>DeleteAsync</c> / <c>DeleteWithDerivativesAsync</c>.
    /// </summary>
    public sealed class FileUploadServiceTests : IDisposable
    {
        private static readonly byte[] PngHeader = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly byte[] JpegHeader = { 0xFF, 0xD8, 0xFF };

        private readonly string _root;
        private readonly FileUploadService _service;

        public FileUploadServiceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "pvzf-upload-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _service = new FileUploadService(new FakeEnv(_root));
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

        private static byte[] Png(int padTo = 16)
        {
            byte[] buf = new byte[Math.Max(padTo, PngHeader.Length)];
            Array.Copy(PngHeader, buf, PngHeader.Length);
            return buf;
        }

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
            byte[] jpeg = new byte[16];
            Array.Copy(JpegHeader, jpeg, JpegHeader.Length);
            IFormFile file = FileFrom(jpeg, "a.png", "image/png");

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
            byte[] webp = new byte[16];
            Encoding.ASCII.GetBytes("RIFF").CopyTo(webp, 0);
            Encoding.ASCII.GetBytes("WEBP").CopyTo(webp, 8);
            IFormFile file = FileFrom(webp, "a.webp", "image/webp");

            string path = await _service.UploadAsync(file, "uploads/x", new[] { ".webp" }, 1024);
            Assert.EndsWith(".webp", path);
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
