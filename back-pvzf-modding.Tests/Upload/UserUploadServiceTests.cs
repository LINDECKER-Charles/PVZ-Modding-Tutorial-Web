using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Tests.TestDoubles;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// Remplacement d'avatar sur disque réel (wwwroot temporaire, vrais services d'envoi et de
    /// dérivés) : un envoi refusé ne doit jamais coûter l'avatar en place.
    /// </summary>
    public sealed class UserUploadServiceTests : IDisposable
    {
        private readonly string _root;
        private readonly UserUploadService _service;
        private readonly User _user = new() { Id = 5, Email = "u@t", Slug = "u", Password = "x", Role = "USER" };

        public UserUploadServiceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "pvzf-avatar-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            FakeEnv env = new(_root);
            ImageDecodeGuard guard = new();
            _service = new UserUploadService(
                new FileUploadService(env, guard),
                new ImageProcessingService(env, NullLogger<ImageProcessingService>.Instance, guard),
                NullLogger<UserUploadService>.Instance);
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* best-effort */ }
        }

        private static IFormFile Png(Rgba32 color, string name = "avatar.png")
        {
            MemoryStream stream = new();
            using (Image<Rgba32> image = new(300, 300, color))
                image.SaveAsPng(stream);
            stream.Position = 0;
            return new FormFile(stream, 0, stream.Length, "file", name) { Headers = new HeaderDictionary() };
        }

        private string Full(string relative) => Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));

        private string[] AvatarFiles() =>
            Directory.EnumerateFiles(Full(UserUploadPaths.For(_user.Id, UploadCategory.Avatar)))
                .Select(Path.GetFileName).Order().ToArray()!;

        [Fact]
        public async Task RejectedUpload_LeavesTheCurrentAvatarAndItsDerivativesInPlace()
        {
            _user.PdpPath = (await _service.UpdatePdpAsync(Png(new Rgba32(255, 0, 0)), _user)).StoredPath;
            string[] before = AvatarFiles();

            byte[] notAnImage = { 1, 2, 3, 4 };
            IFormFile rejected = new FormFile(new MemoryStream(notAnImage), 0, notAnImage.Length, "file", "fake.png")
            {
                Headers = new HeaderDictionary()
            };
            await Assert.ThrowsAsync<ArgumentException>(() => _service.UpdatePdpAsync(rejected, _user));

            Assert.True(File.Exists(Full(_user.PdpPath)));
            Assert.Equal(before, AvatarFiles());
        }

        [Fact]
        public async Task Replacement_IsWrittenUnderANewName_AndThePreviousOneIsOnlyDeletedOnRequest()
        {
            string previous = (await _service.UpdatePdpAsync(Png(new Rgba32(255, 0, 0)), _user)).StoredPath;
            _user.PdpPath = previous;

            string current = (await _service.UpdatePdpAsync(Png(new Rgba32(0, 0, 255), "AVATAR.PNG"), _user)).StoredPath;

            Assert.NotEqual(previous, current);
            Assert.True(File.Exists(Full(previous)));
            using (Image<Rgba32> written = await Image.LoadAsync<Rgba32>(Full(current)))
                Assert.Equal(new Rgba32(0, 0, 255), written[150, 150]);

            await _service.DeletePdpAsync(previous);

            string previousBase = Path.GetFileNameWithoutExtension(previous);
            string currentBase = Path.GetFileNameWithoutExtension(current);
            Assert.DoesNotContain(AvatarFiles(), f => f.StartsWith(previousBase + ".", StringComparison.Ordinal));
            Assert.All(AvatarFiles(), f => Assert.StartsWith(currentBase + ".", f));
        }

        [Fact]
        public async Task DeletePdp_IgnoresAMissingPathAndTheDefaultPlaceholder()
        {
            await _service.DeletePdpAsync(null);
            await _service.DeletePdpAsync("  ");
            await _service.DeletePdpAsync("assets/default-avatar.png");
        }
    }
}
