using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using Xunit;

namespace BoilerplateJWT.Tests.Email
{
    /// <summary>
    /// Tests purs d'<see cref="EmailFormateur"/> : composition du sujet, du lien localisé
    /// (langue canonicalisée, repli défaut), encodage URL du token et encodage HTML de l'email.
    /// </summary>
    public class EmailFormateurTests
    {
        private static User NewUser(string email) => new()
        {
            Id = 1,
            Email = email,
            Slug = "user",
            Username = "user",
            Password = "x",
            Role = "USER"
        };

        [Fact]
        public void Verification_BuildsSubjectAndLocalizedLink()
        {
            EmailContent content = EmailFormateur.FormateVerificationEmail(
                "PVZF", "https://app.test", NewUser("a@test.local"), "tok en", "fr");

            Assert.Equal("PVZF - Vérification de votre compte", content.Subject);
            // Langue canonique dans le chemin + token URL-encodé (espace -> +) dans le fragment :
            // jamais envoyé au serveur, donc absent des journaux et du Referer.
            Assert.Contains("https://app.test/fr/verify#token=tok+en", content.Body);
            Assert.DoesNotContain("?token=", content.Body);
            Assert.Contains("a@test.local", content.Body);
        }

        [Fact]
        public void Reset_BuildsSubjectAndLocalizedLink()
        {
            EmailContent content = EmailFormateur.FormateResetPasswordEmail(
                "PVZF", "https://app.test", NewUser("b@test.local"), "abc/def", "en");

            // Sujet localisé selon la langue demandée (templates i18n).
            Assert.Equal("PVZF - Password reset", content.Subject);
            Assert.Contains("https://app.test/en/reset#token=abc%2Fdef", content.Body);
            Assert.DoesNotContain("?token=", content.Body);
        }

        [Fact]
        public void UnsupportedOrNullLanguage_FallsBackToDefault()
        {
            EmailContent fromNull = EmailFormateur.FormateVerificationEmail(
                "App", "https://h", NewUser("c@test.local"), "t", null);
            EmailContent fromGarbage = EmailFormateur.FormateVerificationEmail(
                "App", "https://h", NewUser("c@test.local"), "t", "xx-not-a-lang");

            Assert.Contains($"https://h/{SupportedLanguages.Default}/verify", fromNull.Body);
            Assert.Contains($"https://h/{SupportedLanguages.Default}/verify", fromGarbage.Body);
        }

        [Fact]
        public void EmailContainingHtml_IsEncoded()
        {
            EmailContent content = EmailFormateur.FormateVerificationEmail(
                "App", "https://h", NewUser("x<script>@t"), "t", "en");

            // L'email injecté est HTML-encodé : pas de balise script brute dans le corps.
            Assert.DoesNotContain("<script>", content.Body);
            Assert.Contains("&lt;script&gt;", content.Body);
        }
    }
}
