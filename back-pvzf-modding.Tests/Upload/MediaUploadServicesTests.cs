using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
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
            RecordingUpload upload = new("uploads/users/7/forum/x.webp");
            RecordingImageProcessing img = new(new ImageDerivativesResult("uploads/users/7/forum/x.webp", "srcset", 800, 600));
            ForumMediaUploadService service = new(upload, img);

            ForumMediaUploadResult result = await service.UploadAsync(DummyFile(), userId: 7);

            // Rangé sous le dossier forum de l'auteur (feature 40).
            Assert.Equal("uploads/users/7/forum", upload.LastTargetFolder);
            Assert.Equal(8 * 1024 * 1024, upload.LastMaxSize);
            Assert.Contains(".gif", upload.LastAllowedExtensions!);
            Assert.Equal("uploads/users/7/forum/x.webp", result.Url);
            Assert.Equal("srcset", result.Srcset);
            Assert.Equal(800, result.Width);
            Assert.Equal(600, result.Height);
        }

        // ---- Tutorial ----

        [Fact]
        public async Task Tutorial_DelegatesToLessonMediaFolder_AndMapsDerivatives()
        {
            RecordingUpload upload = new("uploads/users/9/lesson/x.webp");
            RecordingImageProcessing img = new(new ImageDerivativesResult("uploads/users/9/lesson/x.webp", "ss", 1, 2));
            TutorialMediaUploadService service = new(upload, img);

            TutorialMediaUploadResult result = await service.UploadAsync(DummyFile(), userId: 9);

            // Rangé sous le dossier lesson de l'auteur (feature 40).
            Assert.Equal("uploads/users/9/lesson", upload.LastTargetFolder);
            Assert.Equal("uploads/users/9/lesson/x.webp", result.Url);
            Assert.Equal("ss", result.Srcset);
        }

        // ---- Avatar ----

        [Fact]
        public async Task Avatar_WritesAVersionedName_LeavesThePreviousOne_AndStoresPrimary()
        {
            RecordingUpload upload = new("uploads/users/1/avatar/1_pdp_v.png");
            RecordingImageProcessing img = new(new ImageDerivativesResult("uploads/users/1/avatar/1_pdp_v.webp", "32w 64w", 256, 256));
            UserUploadService service = new(upload, img, NullLogger<UserUploadService>.Instance);

            User user = new() { Id = 1, Email = "u@t", Slug = "u", Password = "x", Role = "USER", PdpPath = "uploads/profile-pictures/old.webp" };

            AvatarUploadResult result = await service.UpdatePdpAsync(DummyFile("a.PNG"), user);

            // L'ancien avatar reste servi : l'appelant le libère après enregistrement du nouveau.
            Assert.Empty(upload.DeletedWithDerivatives);
            // Nom versionné {id}_pdp_{version}.{ext}, rangé sous le dossier avatar de l'utilisateur (feature 40).
            Assert.Matches("^1_pdp_[0-9a-f]{32}\\.png$", upload.LastFileName);
            Assert.Equal("uploads/users/1/avatar", upload.LastTargetFolder);
            Assert.Equal("uploads/users/1/avatar/1_pdp_v.webp", result.StoredPath);
            // Largeurs générées bornées par la dimension réelle (256 >= toutes).
            Assert.Equal(new[] { 32, 64, 128, 256 }, result.VariantWidths);
        }

        [Fact]
        public async Task Avatar_EmptySrcset_YieldsNoVariantWidths()
        {
            RecordingUpload upload = new("uploads/profile-pictures/2_pdp.png");
            // Repli sur original : srcset vide -> aucune largeur exposée.
            RecordingImageProcessing img = new(new ImageDerivativesResult("uploads/profile-pictures/2_pdp.png", string.Empty, 0, 0));
            UserUploadService service = new(upload, img, NullLogger<UserUploadService>.Instance);

            User user = new() { Id = 2, Email = "u@t", Slug = "u2", Password = "x", Role = "USER", PdpPath = null };

            AvatarUploadResult result = await service.UpdatePdpAsync(DummyFile(), user);

            Assert.Empty(result.VariantWidths);
            Assert.False(upload.DeletedWithDerivatives.Any());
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

            public Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder) =>
                Task.FromResult<string?>($"{destFolder.TrimEnd('/')}/{Path.GetFileName(sourceRelative)}");
        }

        private sealed class RecordingImageProcessing : IImageProcessingService
        {
            private readonly ImageDerivativesResult _result;
            public RecordingImageProcessing(ImageDerivativesResult result) => _result = result;

            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath)
                => Task.FromResult(_result);

            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath, IReadOnlyCollection<int> targetWidths)
                => Task.FromResult(_result);

            public Task<string?> GetOrCreateVariantAsync(string relativeOriginalPath, int maxDimension)
                => Task.FromResult<string?>(null);
        }
    }
}
