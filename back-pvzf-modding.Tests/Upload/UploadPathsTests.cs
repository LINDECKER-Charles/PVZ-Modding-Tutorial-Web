using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// Confinement des références média à <c>wwwroot/uploads</c> (lecture d'export, duplication,
    /// suppression) et refus en amont des URLs de bloc qui en sortiraient.
    /// </summary>
    public sealed class UploadPathsTests
    {
        private static readonly string WebRoot = Path.Combine(Path.GetTempPath(), "pvzf-webroot-tests");

        [Theory]
        [InlineData("uploads/users/3/lesson/a.png")]
        [InlineData("/uploads/lesson-media/b.webp")]
        [InlineData("uploads\\forum-media\\c.jpg")]
        public void TryResolve_AcceptsPathsUnderUploads(string relative)
        {
            Assert.True(UploadPaths.TryResolve(WebRoot, relative, out string full));
            Assert.StartsWith(Path.Combine(Path.GetFullPath(WebRoot), "uploads") + Path.DirectorySeparatorChar, full);
        }

        [Theory]
        [InlineData("uploads/lesson-media/../../appsettings.json")]
        [InlineData("uploads/users/1/lesson/../../../../etc/passwd.png")]
        [InlineData("../secret.png")]
        [InlineData("uploads")]
        [InlineData("uploadsX/a.png")]
        [InlineData("index.html")]
        [InlineData("")]
        [InlineData(null)]
        public void TryResolve_RejectsAnythingOutsideUploads(string? relative)
        {
            Assert.False(UploadPaths.TryResolve(WebRoot, relative, out string full));
            Assert.Equal(string.Empty, full);
        }

        [Theory]
        [InlineData("uploads/lesson-media/../../../x.png")]
        [InlineData("/uploads/users/1/lesson/../messages/9/x.jpg")]
        [InlineData("uploads/users/1/lesson/..\\..\\2\\avatar\\x.webp")]
        public void IsAllowedMediaUrl_RejectsTraversal(string url)
        {
            Assert.False(TutorialContent.IsAllowedMediaUrl(url));
        }

        [Theory]
        [InlineData("uploads/lesson-media/x.png")]
        [InlineData("/uploads/users/1/lesson/3f2a.640.webp")]
        public void IsAllowedMediaUrl_KeepsLegitimateUploads(string url)
        {
            Assert.True(TutorialContent.IsAllowedMediaUrl(url));
        }
    }
}
