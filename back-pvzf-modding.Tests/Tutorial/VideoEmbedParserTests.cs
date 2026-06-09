using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    public class VideoEmbedParserTests
    {
        // --- YouTube : formes valides ---

        [Theory]
        [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("http://youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://youtu.be/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/v/dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=42s")]
        [InlineData("https://www.youtube.com/watch?feature=share&v=dQw4w9WgXcQ")]
        public void TryParse_YouTube_Valid_ExtractsIdAndCanonical(string url)
        {
            bool ok = VideoEmbedParser.TryParse(VideoProvider.Youtube, url, out VideoEmbed embed);

            Assert.True(ok);
            Assert.Equal(VideoProvider.Youtube, embed.Provider);
            Assert.Equal("dQw4w9WgXcQ", embed.VideoId);
            Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", embed.CanonicalUrl);
        }

        [Fact]
        public void TryParse_YouTube_TrimsWhitespace()
        {
            Assert.True(VideoEmbedParser.TryParse(
                VideoProvider.Youtube, "  https://youtu.be/dQw4w9WgXcQ  ", out VideoEmbed embed));
            Assert.Equal("dQw4w9WgXcQ", embed.VideoId);
        }

        // --- YouTube : invalides ---

        [Theory]
        [InlineData("https://www.youtube.com/watch?v=short")]      // id trop court
        [InlineData("https://www.youtube.com/watch?v=waytoolongid")] // id trop long
        [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]    // mauvais host
        [InlineData("https://vimeo.com/123456")]                   // mauvais provider
        [InlineData("not a url")]
        public void TryParse_YouTube_Invalid_ReturnsFalse(string url)
        {
            Assert.False(VideoEmbedParser.TryParse(VideoProvider.Youtube, url, out VideoEmbed embed));
            Assert.Equal(default, embed);
        }

        // --- Vimeo : formes valides ---

        [Theory]
        [InlineData("https://vimeo.com/123456", "123456")]
        [InlineData("https://www.vimeo.com/123456789", "123456789")]
        [InlineData("https://player.vimeo.com/video/123456", "123456")]
        [InlineData("vimeo.com/123456", "123456")]
        [InlineData("https://vimeo.com/channels/staffpicks/123456", "123456")]
        [InlineData("https://vimeo.com/groups/shorts/videos/123456", "123456")]
        [InlineData("https://vimeo.com/123456?h=abc#frag", "123456")]
        public void TryParse_Vimeo_Valid_ExtractsId(string url, string expectedId)
        {
            bool ok = VideoEmbedParser.TryParse(VideoProvider.Vimeo, url, out VideoEmbed embed);

            Assert.True(ok);
            Assert.Equal(VideoProvider.Vimeo, embed.Provider);
            Assert.Equal(expectedId, embed.VideoId);
            Assert.Equal($"https://vimeo.com/{expectedId}", embed.CanonicalUrl);
        }

        [Theory]
        [InlineData("https://vimeo.com/12345")]    // 5 chiffres < 6
        [InlineData("https://vimeo.com/abcdef")]   // non numérique
        [InlineData("https://youtu.be/dQw4w9WgXcQ")] // mauvais provider
        public void TryParse_Vimeo_Invalid_ReturnsFalse(string url) =>
            Assert.False(VideoEmbedParser.TryParse(VideoProvider.Vimeo, url, out _));

        // --- Communs ---

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void TryParse_NullOrWhitespace_ReturnsFalse(string? url)
        {
            Assert.False(VideoEmbedParser.TryParse(VideoProvider.Youtube, url, out _));
            Assert.False(VideoEmbedParser.TryParse(VideoProvider.Vimeo, url, out _));
        }

        [Fact]
        public void TryParse_UnknownProvider_ReturnsFalse()
        {
            // valeur d'enum hors plage -> branche _ => false
            Assert.False(VideoEmbedParser.TryParse(
                (VideoProvider)999, "https://youtu.be/dQw4w9WgXcQ", out _));
        }
    }
}
