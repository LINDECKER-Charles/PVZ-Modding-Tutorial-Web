using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using Xunit;

namespace BoilerplateJWT.Tests.Email
{
    /// <summary>
    /// <see cref="EmailPlainText"/> : la partie texte garde les URL des liens, convertit les
    /// sauts de ligne et ne réinterprète jamais un texte visiteur encodé comme du balisage.
    /// </summary>
    public class EmailPlainTextTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void FromHtml_Blank_ReturnsEmpty(string? html)
        {
            Assert.Equal(string.Empty, EmailPlainText.FromHtml(html));
        }

        [Fact]
        public void FromHtml_LinkLabelDiffersFromUrl_KeepsBoth()
        {
            string text = EmailPlainText.FromHtml("Clic : <a href=\"https://a.test/x?t=1&amp;u=2\">Ouvrir</a>");

            Assert.Equal("Clic : Ouvrir: https://a.test/x?t=1&u=2", text);
        }

        [Fact]
        public void FromHtml_LinkLabelIsUrl_KeepsUrlOnce()
        {
            Assert.Equal("https://a.test", EmailPlainText.FromHtml("<a href=\"https://a.test\">https://a.test</a>"));
        }

        [Fact]
        public void FromHtml_EmptyLabel_KeepsUrl()
        {
            Assert.Equal("https://a.test", EmailPlainText.FromHtml("<a class=\"btn\" href=\"https://a.test\"><img src=\"x\"/></a>"));
        }

        [Fact]
        public void FromHtml_BreaksAndParagraphs_BecomeNewLines()
        {
            string text = EmailPlainText.FromHtml("<p>Un</p><p>Deux<br>Trois<BR />Quatre</p>");

            Assert.Equal("Un\n\nDeux\nTrois\nQuatre", text);
        }

        [Fact]
        public void FromHtml_EncodedVisitorMarkup_StaysLiteralText()
        {
            string text = EmailPlainText.FromHtml("Message :<br/>&lt;script&gt;alert(1)&lt;/script&gt; &amp; co");

            Assert.Equal("Message :\n<script>alert(1)</script> & co", text);
        }

        [Fact]
        public void FromHtml_VerificationTemplate_KeepsTokenLink()
        {
            User user = new() { Id = 1, Email = "a@test.local", Slug = "a", Username = "a", Password = "x", Role = "USER" };
            EmailContent content = EmailFormateur.FormateVerificationEmail("PVZF", "https://app.test", user, "tok en", "en");

            string text = EmailPlainText.FromHtml(content.Body);

            Assert.Contains("https://app.test/en/verify#token=tok+en", text);
            Assert.DoesNotContain("<", text);
        }

        [Fact]
        public void FromHtml_ContactNotification_PreservesVisitorLines()
        {
            EmailContent content = EmailFormateur.FormateContactNotificationEmail(
                "PVZF", ContactRequestType.Problem, "v@test.local", "Sujet <b>", "Ligne 1\nLigne 2", new DateTime(2026, 1, 2, 3, 4, 0, DateTimeKind.Utc));

            string text = EmailPlainText.FromHtml(content.Body);

            Assert.Contains("Sujet : Sujet <b>", text);
            Assert.Contains("Ligne 1\nLigne 2", text);
        }
    }
}
