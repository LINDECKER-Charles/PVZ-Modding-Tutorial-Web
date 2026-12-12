using System.Net;
using System.Text.RegularExpressions;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    /// <summary>
    /// Version texte des gabarits HTML d'<see cref="EmailFormateur"/> (balisage minimal :
    /// liens, retours à la ligne, paragraphes). Les liens gardent leur URL, sans quoi la
    /// partie texte d'un e-mail de vérification ou de réinitialisation serait inutilisable.
    /// </summary>
    public static partial class EmailPlainText
    {
        private const int RegexTimeoutMs = 1000;

        public static string FromHtml(string? html)
        {
            if (string.IsNullOrWhiteSpace(html))
                return string.Empty;

            string text = AnchorRegex().Replace(html, match =>
            {
                string href = match.Groups["href"].Value.Trim();
                string label = TagRegex().Replace(match.Groups["label"].Value, string.Empty).Trim();
                return label.Length == 0 || string.Equals(WebUtility.HtmlDecode(label), WebUtility.HtmlDecode(href), StringComparison.Ordinal)
                    ? href
                    : $"{label}: {href}";
            });
            text = LineBreakRegex().Replace(text, "\n");
            text = ParagraphEndRegex().Replace(text, "\n\n");
            text = TagRegex().Replace(text, string.Empty);
            // Décodage en dernier : un « &lt;b&gt; » saisi par un visiteur reste du texte.
            text = WebUtility.HtmlDecode(text);

            IEnumerable<string> lines = text.Replace("\r\n", "\n").Split('\n').Select(line => line.TrimEnd());
            return string.Join("\n", lines).Trim();
        }

        [GeneratedRegex("<a\\s[^>]*?href\\s*=\\s*\"(?<href>[^\"]*)\"[^>]*>(?<label>.*?)</a\\s*>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, RegexTimeoutMs)]
        private static partial Regex AnchorRegex();

        [GeneratedRegex("<br\\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeoutMs)]
        private static partial Regex LineBreakRegex();

        [GeneratedRegex("</p\\s*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeoutMs)]
        private static partial Regex ParagraphEndRegex();

        [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant, RegexTimeoutMs)]
        private static partial Regex TagRegex();
    }
}
