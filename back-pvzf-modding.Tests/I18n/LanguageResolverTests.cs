using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using Xunit;

namespace BoilerplateJWT.Tests.I18n
{
    /// <summary>
    /// Tests du matching robuste Accept-Language et de la chaîne de priorité
    /// (cf. spec i18n-system §3). Logique pure : aucune dépendance externe.
    /// </summary>
    public class LanguageResolverTests
    {
        private readonly LanguageResolver _resolver = new();

        // --- FromAcceptLanguage : exact, neutre, alias ---

        [Theory]
        [InlineData("fr", "fr")]                                   // exact
        [InlineData("fr-CA", "fr")]                                // neutre fr-CA -> fr
        [InlineData("fr-BE", "fr")]
        [InlineData("en-US", "en")]                                // neutre en-* -> en
        [InlineData("en-GB", "en")]
        [InlineData("es-MX", "es")]
        [InlineData("FR", "fr")]                                   // casse normalisée
        [InlineData("EN-gb", "en")]
        public void FromAcceptLanguage_ResolvesRegionalToNeutral(string header, string expected)
        {
            Assert.Equal(expected, _resolver.FromAcceptLanguage(header));
        }

        [Theory]
        [InlineData("zh", "zh-Hans")]
        [InlineData("zh-CN", "zh-Hans")]
        [InlineData("zh-SG", "zh-Hans")]
        [InlineData("zh-TW", "zh-Hans")]                           // traditionnel -> simplifié
        [InlineData("zh-HK", "zh-Hans")]
        [InlineData("zh-Hant", "zh-Hans")]
        [InlineData("zh-Hans", "zh-Hans")]
        public void FromAcceptLanguage_MapsChineseVariantsToSimplified(string header, string expected)
        {
            Assert.Equal(expected, _resolver.FromAcceptLanguage(header));
        }

        // --- Pondération q ---

        [Fact]
        public void FromAcceptLanguage_HonorsQualityOrdering()
        {
            // en a un q plus faible que fr -> fr gagne malgré l'ordre d'apparition.
            Assert.Equal("fr", _resolver.FromAcceptLanguage("en;q=0.5,fr;q=0.9"));
        }

        [Fact]
        public void FromAcceptLanguage_IgnoresZeroQuality()
        {
            // fr;q=0 est exclu -> on retombe sur en.
            Assert.Equal("en", _resolver.FromAcceptLanguage("fr;q=0,en;q=0.8"));
        }

        [Fact]
        public void FromAcceptLanguage_RealWorldHeader_PicksHighestSupported()
        {
            // fr-CA (neutre fr) est exact-matché dès le 1er passage via "fr" présent.
            Assert.Equal("fr", _resolver.FromAcceptLanguage("fr-CA,fr;q=0.9,en-US;q=0.8,en;q=0.7"));
        }

        [Fact]
        public void FromAcceptLanguage_ExactMatchBeatsNeutralOfHigherRankedTag()
        {
            // Deux passes : tous les exacts d'abord. es-MX (neutre es) n'est atteint
            // qu'au 2e passage, donc en (exact) gagne bien qu'il soit moins prioritaire.
            Assert.Equal("en", _resolver.FromAcceptLanguage("es-MX,en"));
        }

        [Fact]
        public void FromAcceptLanguage_AliasIsResolvedInFirstPass()
        {
            // zh-TW est un alias direct (1er passage) -> bat le neutre de en-GB.
            Assert.Equal("zh-Hans", _resolver.FromAcceptLanguage("zh-TW,en-GB"));
        }

        // --- Replis ---

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void FromAcceptLanguage_EmptyHeader_ReturnsDefault(string? header)
        {
            Assert.Equal(SupportedLanguages.Default, _resolver.FromAcceptLanguage(header));
        }

        [Theory]
        [InlineData("de-DE,it,ru")]                                // aucune supportée
        [InlineData("xx-YY")]
        public void FromAcceptLanguage_NoSupportedLanguage_ReturnsDefault(string header)
        {
            Assert.Equal(SupportedLanguages.Default, _resolver.FromAcceptLanguage(header));
        }

        [Fact]
        public void FromAcceptLanguage_MixedUnsupportedThenSupported_PicksSupported()
        {
            Assert.Equal("ja", _resolver.FromAcceptLanguage("de,ja;q=0.5"));
        }

        // --- Resolve : chaîne de priorité explicite > compte > Accept-Language ---

        [Fact]
        public void Resolve_ExplicitChoice_WinsOverEverything()
        {
            Assert.Equal("fr", _resolver.Resolve("fr", "ja", "ko,en"));
        }

        [Fact]
        public void Resolve_UnsupportedExplicit_FallsBackToUserPreference()
        {
            Assert.Equal("ja", _resolver.Resolve("xx", "ja", "fr"));
        }

        [Fact]
        public void Resolve_UnsupportedPreference_FallsBackToAcceptLanguage()
        {
            Assert.Equal("fr", _resolver.Resolve(null, "xx", "fr-CA,de;q=0.5"));
        }

        [Fact]
        public void Resolve_AllNullOrUnsupported_ReturnsDefault()
        {
            Assert.Equal(SupportedLanguages.Default, _resolver.Resolve(null, null, null));
        }

        [Fact]
        public void Resolve_NormalizesExplicitCaseAndAlias()
        {
            Assert.Equal("zh-Hans", _resolver.Resolve("ZH-hans", null, null));
        }
    }
}
