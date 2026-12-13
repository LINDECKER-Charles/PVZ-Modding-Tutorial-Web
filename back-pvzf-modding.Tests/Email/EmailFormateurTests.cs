using System.Text.RegularExpressions;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using BoilerplateJWT.Infrastructure.Services.External.Email.Templates;
using Xunit;

namespace BoilerplateJWT.Tests.Email
{
    /// <summary>
    /// Tests purs d'<see cref="EmailFormateur"/> et du gabarit <see cref="EmailLayout"/> : sujet,
    /// lien localisé (langue canonicalisée, repli défaut), encodage URL du jeton et HTML des
    /// données utilisateur, couverture des 8 langues, partie texte explicite, images hébergées.
    /// </summary>
    public class EmailFormateurTests
    {
        private const string BaseUrl = "https://app.test";

        private static User NewUser(string email, string? username = "user") => new()
        {
            Id = 1,
            Email = email,
            Slug = "user",
            Username = username,
            Password = "x",
            Role = "USER"
        };

        public static TheoryData<string> Languages()
        {
            TheoryData<string> data = new();
            foreach (string lang in SupportedLanguages.All.Keys)
                data.Add(lang);
            return data;
        }

        private static int Occurrences(string text, string value) =>
            Regex.Matches(text, Regex.Escape(value)).Count;

        [Fact]
        public void Verification_BuildsSubjectAndLocalizedLink()
        {
            EmailContent content = EmailFormateur.FormateVerificationEmail(
                "PVZF", BaseUrl, NewUser("a@test.local"), "tok en", "fr");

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
                "PVZF", BaseUrl, NewUser("b@test.local"), "abc/def", "en");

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
            Assert.Contains($"lang=\"{SupportedLanguages.Default}\"", fromGarbage.Body);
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

        [Fact]
        public void Catalog_CoversEverySupportedLanguage()
        {
            Assert.Equal(
                SupportedLanguages.All.Keys.OrderBy(k => k, StringComparer.Ordinal),
                EmailCopy.Languages.OrderBy(k => k, StringComparer.Ordinal));
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void AccountEmails_RenderCompletely_InEveryLanguage(string lang)
        {
            User user = NewUser("d@test.local", "Zed");
            (EmailContent Content, string Link, TimeSpan Lifetime)[] emails =
            [
                (EmailFormateur.FormateVerificationEmail("PVZF", BaseUrl, user, "tok", lang), $"{BaseUrl}/{lang}/verify#token=tok", VerificationToken.Lifetime),
                (EmailFormateur.FormateResetPasswordEmail("PVZF", BaseUrl, user, "tok", lang), $"{BaseUrl}/{lang}/reset#token=tok", ResetToken.Lifetime),
            ];

            foreach ((EmailContent content, string link, TimeSpan lifetime) in emails)
            {
                Assert.StartsWith("PVZF - ", content.Subject);
                Assert.StartsWith("<!DOCTYPE html>", content.Body);
                Assert.Contains($"<html lang=\"{lang}\"", content.Body);
                Assert.Equal(2, Occurrences(content.Body, $"href=\"{link}\"")); // bouton + lien de secours
                // Aucun paramètre de gabarit oublié.
                Assert.DoesNotMatch(@"\{\d\}", content.Body);
                // Bien sous le seuil de troncature de Gmail (102 Ko).
                Assert.True(content.Body.Length < 40_000, $"{lang}: {content.Body.Length} caractères");

                Assert.NotNull(content.TextBody);
                string text = content.TextBody!;
                Assert.Equal(1, Occurrences(text, link));
                Assert.Contains("Zed", text);
                Assert.Contains(((int)lifetime.TotalMinutes).ToString(), text);
                Assert.DoesNotMatch(@"\{\d\}", text);
                // Ni balisage ni CSS dans la partie texte.
                Assert.DoesNotContain("<", text);
                Assert.DoesNotContain("{", text);
                Assert.DoesNotContain("\r", text);
            }
        }

        [Fact]
        public void Username_IsEncodedInHtml_AndRawInText()
        {
            EmailContent content = EmailFormateur.FormateResetPasswordEmail(
                "PVZF", BaseUrl, NewUser("e@test.local", "<b>Zed</b>"), "t", "en");

            Assert.Contains("Hi &lt;b&gt;Zed&lt;/b&gt;,", content.Body);
            Assert.DoesNotContain("<b>Zed", content.Body);
            Assert.Contains("Hi <b>Zed</b>,", content.TextBody);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("   ")]
        public void MissingUsername_UsesAnonymousGreeting(string? username)
        {
            EmailContent content = EmailFormateur.FormateVerificationEmail(
                "PVZF", BaseUrl, NewUser("f@test.local", username), "t", "fr");

            Assert.Contains("Bonjour,", content.TextBody);
        }

        [Fact]
        public void Images_AreHostedUnderTheSiteOrigin()
        {
            EmailContent content = EmailFormateur.FormateVerificationEmail(
                "PVZF", "https://app.test/", NewUser("g@test.local"), "t", "en");

            Assert.Contains($"src=\"https://app.test/{EmailAssets.Folder}/{EmailAssets.Logo.File}\"", content.Body);
            Assert.Contains($"src=\"https://app.test/{EmailAssets.Folder}/{EmailAssets.MascotteProtips.File}\"", content.Body);
            Assert.Contains("https://app.test/assets/fonts/luckiest-guy-latin.woff2", content.Body);
            // Images décoratives : le message reste complet quand le client les bloque.
            Assert.DoesNotMatch("<img(?![^>]*alt=\"\")", content.Body);
        }

        [Theory]
        [InlineData("")]
        [InlineData("/relative")]
        [InlineData("ftp://app.test")]
        public void NonHttpBaseUrl_ReferencesNoRemoteResource(string baseUrl)
        {
            EmailContent content = EmailFormateur.FormateResetPasswordEmail(
                "PVZF", baseUrl, NewUser("h@test.local"), "t", "en");

            Assert.DoesNotContain("<img", content.Body);
            Assert.DoesNotContain("@font-face", content.Body);
        }

        [Fact]
        public void HostedImages_ExistInFrontPublicAssets()
        {
            string folder = Path.Combine(RepoRoot(), "front-pvzf-modding", "public", EmailAssets.Folder);
            EmailImage[] images =
            [
                EmailAssets.Logo, EmailAssets.MascotteProtips, EmailAssets.MascotteThinking,
                EmailAssets.MascotteWarning, EmailAssets.Sun, EmailAssets.Lock,
            ];

            foreach (EmailImage image in images)
                Assert.True(File.Exists(Path.Combine(folder, image.File)), $"{image.File} absent de {folder}");
        }

        [Fact]
        public void ContactNotification_EncodesVisitorInput_AndLinksTheAdminPanel()
        {
            EmailContent content = EmailFormateur.FormateContactNotificationEmail(
                "PVZF", BaseUrl, ContactRequestType.Problem, "v@test.local", "Sujet <b>",
                "Ligne 1\r\n<script>x</script>", new DateTime(2026, 1, 2, 3, 4, 0, DateTimeKind.Utc));

            Assert.Equal("PVZF - Nouvelle demande de contact (Signalement de problème)", content.Subject);
            Assert.Contains("Sujet &lt;b&gt;", content.Body);
            Assert.Contains("Ligne 1<br/>&lt;script&gt;x&lt;/script&gt;", content.Body);
            Assert.DoesNotContain("<script>", content.Body);
            Assert.Contains($"href=\"{BaseUrl}/fr/admin/contact\"", content.Body);
            Assert.Contains("Date (UTC) : 2026-01-02 03:04", content.TextBody);
            Assert.Contains("Ligne 1\n<script>x</script>", content.TextBody);
        }

        [Fact]
        public void ContactNotification_WithoutAbsoluteBaseUrl_HasNoRelativeAdminButton()
        {
            EmailContent content = EmailFormateur.FormateContactNotificationEmail(
                "PVZF", string.Empty, ContactRequestType.Feedback, "v@test.local", "Sujet",
                "Message", new DateTime(2026, 1, 2, 3, 4, 0, DateTimeKind.Utc));

            Assert.DoesNotContain("admin/contact", content.Body);
            Assert.DoesNotContain("admin/contact", content.TextBody);
            Assert.Contains("Message", content.TextBody);
        }

        [Fact]
        public void Styles_AreSplitIntoIndependentBlocks()
        {
            EmailContent content = EmailFormateur.FormateVerificationEmail(
                "PVZF", BaseUrl, NewUser("i@test.local"), "t", "en");

            // Polices, base + mobile, mode sombre : un bloc rejeté n'emporte pas les autres.
            Assert.Matches(@"<style>\s*@media screen \{\s*@font-face", content.Body);
            Assert.Matches(@"<style>\s*:root", content.Body);
            Assert.Matches(@"<style>\s*@media \(prefers-color-scheme: dark\)", content.Body);
        }

        private static string RepoRoot()
        {
            for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "front-pvzf-modding")))
                    return dir.FullName;
            }
            throw new DirectoryNotFoundException("Racine du dépôt introuvable depuis " + AppContext.BaseDirectory);
        }
    }
}
