using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// Tests des wrappers d'upload média (forum / tuto / avatar) : ils délèguent à
    /// <see cref="IFileUploadService"/> (dossier cible, extensions, taille max) puis à
    /// <see cref="IImageProcessingService"/> pour générer les dérivés, et mappent le résultat.
    /// Les dépendances sont des fakes enregistreurs (pas d'I/O réelle).
    /// </summary>
    public class MediaUploadServicesTests
    {
        private static IFormFile DummyFile(string name = "a.png") =>
            new FormFile(new MemoryStream(new byte[] { 1, 2, 3 }), 0, 3, "file", name) { Headers = new HeaderDictionary() };

        // ---- Forum ----

        [Fact]
        public async Task Forum_DelegatesToForumMediaFolder_AndMapsDerivatives()
        {
            RecordingUpload upload = new("uploads/forum-media/x.webp");
            RecordingImageProcessing img = new(new ImageDerivativesResult("uploads/forum-media/x.webp", "srcset", 800, 600));
            ForumMediaUploadService service = new(upload, img);

            ForumMediaUploadResult result = await service.UploadAsync(DummyFile());

            Assert.Equal("uploads/forum-media", upload.LastTargetFolder);
            Assert.Equal(8 * 1024 * 1024, upload.LastMaxSize);
            Assert.Contains(".gif", upload.LastAllowedExtensions!);
            Assert.Equal("uploads/forum-media/x.webp", result.Url);
            Assert.Equal("srcset", result.Srcset);
            Assert.Equal(800, result.Width);
            Assert.Equal(600, result.Height);
        }

        // ---- Tutorial ----

        [Fact]
        public async Task Tutorial_DelegatesToLessonMediaFolder_AndMapsDerivatives()
        {
            RecordingUpload upload = new("uploads/lesson-media/x.webp");
            RecordingImageProcessing img = new(new ImageDerivativesResult("uploads/lesson-media/x.webp", "ss", 1, 2));
            TutorialMediaUploadService service = new(upload, img);

            TutorialMediaUploadResult result = await service.UploadAsync(DummyFile());

            Assert.Equal("uploads/lesson-media", upload.LastTargetFolder);
            Assert.Equal("uploads/lesson-media/x.webp", result.Url);
            Assert.Equal("ss", result.Srcset);
        }

        // ---- Avatar ----

        [Fact]
        public async Task Avatar_CleansPreviousDerivatives_AndStoresPrimary()
        {
            RecordingUpload upload = new("uploads/profile-pictures/1_pdp.png");
            RecordingImageProcessing img = new(new ImageDerivativesResult("uploads/profile-pictures/1_pdp.webp", "32w 64w", 256, 256));
            UserUploadService service = new(upload, img);

            User user = new() { Id = 1, Email = "u@t", Slug = "u", Password = "x", Role = "USER", PdpPath = "uploads/profile-pictures/old.webp" };

            AvatarUploadResult result = await service.UpdatePdpAsync(DummyFile("a.png"), user);

            // Ancien avatar nettoyé avant écriture du nouveau.
            Assert.Contains("uploads/profile-pictures/old.webp", upload.DeletedWithDerivatives);
            // Nom déterministe {id}_pdp.{ext}.
            Assert.Equal("1_pdp.png", upload.LastFileName);
            Assert.Equal("uploads/profile-pictures", upload.LastTargetFolder);
            Assert.Equal("uploads/profile-pictures/1_pdp.webp", result.StoredPath);
            // Largeurs générées bornées par la dimension réelle (256 >= toutes).
            Assert.Equal(new[] { 32, 64, 128, 256 }, result.VariantWidths);
        }

        [Fact]
        public async Task Avatar_EmptySrcset_YieldsNoVariantWidths()
        {
            RecordingUpload upload = new("uploads/profile-pictures/2_pdp.png");
            // Repli sur original : srcset vide -> aucune largeur exposée.
            RecordingImageProcessing img = new(new ImageDerivativesResult("uploads/profile-pictures/2_pdp.png", string.Empty, 0, 0));
            UserUploadService service = new(upload, img);

            User user = new() { Id = 2, Email = "u@t", Slug = "u2", Password = "x", Role = "USER", PdpPath = null };

            AvatarUploadResult result = await service.UpdatePdpAsync(DummyFile(), user);

            Assert.Empty(result.VariantWidths);
            Assert.False(upload.DeletedWithDerivatives.Any()); // pas d'ancien avatar à nettoyer
        }

        // ---- fakes ----

        private sealed class RecordingUpload : IFileUploadService
        {
            private readonly string _returnedPath;
            public string? LastTargetFolder { get; private set; }
            public string[]? LastAllowedExtensions { get; private set; }
            public long LastMaxSize { get; private set; }
            public string? LastFileName { get; private set; }
            public List<string> DeletedWithDerivatives { get; } = new();

            public RecordingUpload(string returnedPath) => _returnedPath = returnedPath;

            public Task<string> UploadAsync(IFormFile file, string targetFolder, string[] allowedExtensions, long maxSizeBytes, string? fileName = null)
            {
                LastTargetFolder = targetFolder;
                LastAllowedExtensions = allowedExtensions;
                LastMaxSize = maxSizeBytes;
                LastFileName = fileName;
                return Task.FromResult(_returnedPath);
            }

            public Task DeleteAsync(string relativePath) => Task.CompletedTask;
            public Task DeleteWithDerivativesAsync(string relativePath)
            {
                DeletedWithDerivatives.Add(relativePath);
                return Task.CompletedTask;
            }
        }

        private sealed class RecordingImageProcessing : IImageProcessingService
        {
            private readonly ImageDerivativesResult _result;
            public RecordingImageProcessing(ImageDerivativesResult result) => _result = result;

            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath)
                => Task.FromResult(_result);

            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath, IReadOnlyCollection<int> targetWidths)
                => Task.FromResult(_result);
        }
    }
}
