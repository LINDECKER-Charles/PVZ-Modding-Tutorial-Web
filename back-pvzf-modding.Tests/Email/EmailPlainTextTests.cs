using BoilerplateJWT.Infrastructure.Services.External.Email;
using Xunit;

namespace BoilerplateJWT.Tests.Email
{
    /// <summary>
    /// <see cref="EmailPlainText"/> : la partie texte garde les URL des liens, convertit les
    /// sauts de ligne et ne réinterprète jamais un texte visiteur encodé comme du balisage.
    /// Repli de l'envoi quand l'e-mail n'a pas de partie texte explicite (les gabarits
    /// d'<see cref="EmailFormateur"/> en fournissent une, testée dans EmailFormateurTests).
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
    }
}
