using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    public class UploadReferenceScannerTests
    {
        [Theory]
        // Schéma hérité (par type).
        [InlineData("![alt](uploads/forum-media/abc.png)", "uploads/forum-media/abc.png")]
        [InlineData("<img src=\"uploads/lesson-media/def.jpeg\" />", "uploads/lesson-media/def.jpeg")]
        [InlineData("voir https://cdn.example.com/uploads/forum-media/x.webp ici", "uploads/forum-media/x.webp")]
        [InlineData("{\"url\":\"uploads/lesson-media/g.gif\",\"alt\":\"x\"}", "uploads/lesson-media/g.gif")]
        // Schéma par utilisateur (feature 40).
        [InlineData("![a](uploads/users/42/forum/abc.png)", "uploads/users/42/forum/abc.png")]
        [InlineData("<img src=\"uploads/users/7/lesson/def.jpeg\" />", "uploads/users/7/lesson/def.jpeg")]
        public void Scan_ExtractsManagedUploadPaths(string source, string expected)
        {
            var result = UploadReferenceScanner.Scan(source);
            Assert.Contains(expected, result);
        }

        [Theory]
        [InlineData("uploads/profile-pictures/avatar.png")]      // autre cycle de vie : ignoré
        [InlineData("uploads/users/3/avatar/3_pdp.webp")]        // avatar par utilisateur : ignoré
        [InlineData("uploads/users/3/messages/8/x.png")]         // message gaté : ignoré (hors texte)
        [InlineData("https://external.site/photo.png")]          // domaine externe : ignoré
        [InlineData("uploads/forum-media/file.exe")]              // extension non-image : ignorée
        [InlineData("uploads/forum-media/")]                      // pas de nom de fichier
        public void Scan_IgnoresUnmanagedOrInvalidPaths(string source)
        {
            Assert.Empty(UploadReferenceScanner.Scan(source));
        }

        [Theory]
        [InlineData("uploads/forum-media/../users/7/avatar/7_pdp.webp")]
        [InlineData("uploads/users/1/forum/../../7/avatar/7_pdp.webp")]
        [InlineData("uploads/lesson-media/../../../etc/x.png")]
        [InlineData("uploads/users/1/lesson/sub/dir.png")]
        public void Scan_RejectsTraversalAndNestedPaths(string source)
        {
            Assert.Empty(UploadReferenceScanner.Scan(source));
        }

        [Theory]
        [InlineData("uploads/users/42/forum/3f2a.640.webp")]
        [InlineData("uploads/users/42/lesson/3f2a-b1_c.jpeg")]
        public void Scan_KeepsDerivativeAndGuidFileNames(string source)
        {
            Assert.Equal(new[] { source }, UploadReferenceScanner.Scan(source));
        }

        [Fact]
        public void ScanOwnedBy_KeepsOnlyTheOwnersPerUserMedia()
        {
            var result = UploadReferenceScanner.ScanOwnedBy(
                4,
                "![a](uploads/users/4/forum/mine.png) ![b](uploads/users/42/forum/theirs.png)",
                "![c](uploads/users/14/lesson/x.png) ![d](uploads/forum-media/legacy.png) UPLOADS/USERS/4/LESSON/Y.PNG");

            Assert.Equal(2, result.Count);
            Assert.Contains("uploads/users/4/forum/mine.png", result);
            Assert.Contains("UPLOADS/USERS/4/LESSON/Y.PNG", result);
        }

        [Fact]
        public void Scan_DeduplicatesAcrossSources_CaseInsensitive()
        {
            var result = UploadReferenceScanner.Scan(
                "![a](uploads/forum-media/dup.png)",
                "encore uploads/forum-media/dup.png et UPLOADS/FORUM-MEDIA/DUP.PNG");

            Assert.Single(result);
        }

        [Fact]
        public void Scan_HandlesMultipleDistinctReferences()
        {
            var result = UploadReferenceScanner.Scan(
                "![1](uploads/forum-media/a.png) ![2](uploads/lesson-media/b.jpg)");

            Assert.Equal(2, result.Count);
            Assert.Contains("uploads/forum-media/a.png", result);
            Assert.Contains("uploads/lesson-media/b.jpg", result);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Scan_ToleratesNullOrEmptySources(string? source)
        {
            Assert.Empty(UploadReferenceScanner.Scan(source));
        }

        [Fact]
        public void Scan_ToleratesNullArray()
        {
            Assert.Empty(UploadReferenceScanner.Scan((string?[])null!));
        }
    }
}
