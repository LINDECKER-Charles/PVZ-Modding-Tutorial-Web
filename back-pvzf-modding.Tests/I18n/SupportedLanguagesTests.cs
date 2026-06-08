using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using Xunit;

namespace BoilerplateJWT.Tests.I18n
{
    public class SupportedLanguagesTests
    {
        [Theory]
        [InlineData("fr")]
        [InlineData("en")]
        [InlineData("zh-Hans")]
        [InlineData("FR")]        // insensible à la casse
        [InlineData("ZH-hans")]
        public void IsSupported_ReturnsTrue_ForKnownCodes(string code)
        {
            Assert.True(SupportedLanguages.IsSupported(code));
        }

        [Theory]
        [InlineData("de")]
        [InlineData("zh-TW")]     // non stocké : c'est un alias résolu côté resolver
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void IsSupported_ReturnsFalse_ForUnknownOrEmpty(string? code)
        {
            Assert.False(SupportedLanguages.IsSupported(code));
        }

        [Theory]
        [InlineData("FR", "fr")]
        [InlineData("zh-hans", "zh-Hans")]
        [InlineData("EN", "en")]
        public void Canonical_NormalizesCasing(string input, string expected)
        {
            Assert.Equal(expected, SupportedLanguages.Canonical(input));
        }

        [Theory]
        [InlineData("de")]
        [InlineData("zh-TW")]
        [InlineData(null)]
        [InlineData("")]
        public void Canonical_ReturnsNull_ForUnsupported(string? input)
        {
            Assert.Null(SupportedLanguages.Canonical(input));
        }

        [Fact]
        public void Default_IsEnglish_AndSupported()
        {
            Assert.Equal("en", SupportedLanguages.Default);
            Assert.True(SupportedLanguages.IsSupported(SupportedLanguages.Default));
        }

        [Fact]
        public void All_ContainsTheEightRetainedLanguages()
        {
            string[] expected = ["zh-Hans", "en", "es", "fr", "vi", "ja", "ko", "uk"];
            Assert.Equal(expected.Length, SupportedLanguages.All.Count);
            foreach (string code in expected)
                Assert.True(SupportedLanguages.All.ContainsKey(code), $"manque {code}");
        }
    }
}
