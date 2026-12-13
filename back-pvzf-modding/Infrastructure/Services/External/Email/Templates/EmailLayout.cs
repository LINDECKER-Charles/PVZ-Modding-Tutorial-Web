using System.Net;
using System.Text;
using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.Infrastructure.Services.External.Email.Templates
{
    /// <summary>
    /// Gabarit unique des e-mails, dans la DA PvZ Fusion du site : bandeau bois, ciel et
    /// mascotte, liseré de pelouse, feuille d'almanach crème, bouton « graine » doré.
    /// <para>
    /// Contraintes des clients de messagerie : mise en page en tableaux, styles en ligne,
    /// aucune variable CSS (palette recopiée de <c>front-pvzf-modding/src/styles/tokens.css</c>).
    /// Chaque cellule porte fond et encre ensemble pour survivre aux modes sombres forcés.
    /// Dégradés, coins arrondis, polices web et mode sombre <c>prefers-color-scheme</c> ne sont
    /// que des améliorations : le relief « autocollant » tient à des bordures pleines, le
    /// bouton est une cellule de tableau, et le message reste complet images bloquées.
    /// </para>
    /// La partie texte est produite depuis le même <see cref="EmailView"/>, jamais depuis le HTML.
    /// </summary>
    public static class EmailLayout
    {
        // Palette PvZ Fusion (tokens.css).
        private const string Outline = "#2b2117";
        private const string Cream = "#fff8e7";
        private const string Parchment = "#f4e7c8";
        private const string ParchmentDeep = "#ead7a8";
        private const string InkStrong = "#3a2a1a";
        private const string Ink = "#463422";
        private const string InkMuted = "#5c4c39";
        private const string InkGold = "#764c05";
        private const string LeafDeep = "#2c5a18";
        private const string Leaf = "#4a8b2c";
        private const string LawnLight = "#a7d94a";
        private const string LawnDark = "#8dc63f";
        private const string Sun = "#fdb827";
        private const string SunCore = "#ffc81f";
        private const string SunDeep = "#f59e1b";
        private const string SunGlow = "#ffe89a";
        private const string GoldFusion = "#e8a317";
        private const string TipBg = "#ffefc0";
        private const string SkyTop = "#7fcbee";
        private const string SkyBottom = "#cfeffb";
        private const string SkyMid = "#a6dcf4";
        private const string WoodLight = "#7d5532";
        private const string Wood = "#6e4a2a";
        private const string WoodDark = "#5a3c22";
        private const string WoodTan = "#c9a06b";
        private const string InkOnWoodMuted = "#efe2c4";
        private const string InkOnWoodSoft = "#e3d2ae";

        // Polices du site d'abord (chargées par les clients qui acceptent @font-face),
        // puis des replis système de même caractère.
        private const string FontDisplay = "'Luckiest Guy','Arial Black','Segoe UI Black',Impact,sans-serif";
        private const string FontHead = "Fredoka,'Trebuchet MS','Segoe UI',Arial,sans-serif";
        private const string FontBody = "Nunito,'Segoe UI',Roboto,'Helvetica Neue',Arial,sans-serif";
        private const string FontMono = "'JetBrains Mono',Consolas,'Courier New',monospace";

        private const string LatinRange = "U+0000-00FF, U+0131, U+0152-0153, U+02BB-02BC, U+02C6, U+02DA, U+02DC, U+0304, U+0308, U+0329, U+2000-206F, U+20AC, U+2122, U+2191, U+2193, U+2212, U+2215, U+FEFF, U+FFFD";
        private const string LatinExtRange = "U+0100-02BA, U+02BD-02C5, U+02C7-02CC, U+02CE-02D7, U+02DD-02FF, U+0304, U+0308, U+0329, U+1D00-1DBF, U+1E00-1E9F, U+1EF2-1EFF, U+2020, U+20A0-20AB, U+20AD-20C0, U+2113, U+2C60-2C7F, U+A720-A7FF";

        /// <summary>(famille, fichier, plage de graisses) : la plage couvre les graisses demandées
        /// par le gabarit, ce qui évite un faux gras synthétisé sur Luckiest Guy.</summary>
        private static readonly (string Family, string File, string Weights)[] WebFonts =
        [
            ("Luckiest Guy", "luckiest-guy", "400 900"),
            ("Fredoka", "fredoka", "300 700"),
            ("Nunito", "nunito", "200 1000"),
        ];

        private const int LawnTiles = 12;

        public static EmailContent Render(EmailView view)
        {
            string? origin = AbsoluteOrigin(view.BaseUrl);
            return new EmailContent(view.Subject, Html(view, origin), Text(view));
        }

        private static string E(string value) => WebUtility.HtmlEncode(value);

        /// <summary>Origine http(s) absolue sans « / » final, ou <c>null</c> : sans elle, ni image
        /// ni police n'est référencée (une URL relative ne se résout pas dans un client mail).</summary>
        internal static string? AbsoluteOrigin(string? baseUrl) =>
            Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                ? baseUrl!.TrimEnd('/')
                : null;

        private static string Img(string? origin, EmailImage image, string style) =>
            origin is null
                ? string.Empty
                : $"""<img src="{E($"{origin}/{EmailAssets.Folder}/{image.File}")}" width="{image.Width}" height="{image.Height}" alt="" style="{style}">""";

        private static string Html(EmailView v, string? origin)
        {
            StringBuilder html = new(16 * 1024);
            html.Append(Head(v, origin));
            html.Append($$"""
<body class="fd-page" style="margin:0;padding:0;width:100%;background:{{Parchment}};word-spacing:normal;-webkit-text-size-adjust:100%;-ms-text-size-adjust:100%;">
<div style="display:none;max-height:0;max-width:0;overflow:hidden;mso-hide:all;font-size:1px;line-height:1px;color:{{Parchment}};opacity:0;">{{E(v.Preheader)}}{{string.Concat(Enumerable.Repeat("&#847;&zwnj;&nbsp;", 60))}}</div>
<div role="article" aria-roledescription="email" aria-label="{{E(v.Subject)}}" lang="{{E(v.Lang)}}" dir="ltr">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{{Parchment}}" class="fd-page" style="background:{{Parchment}};">
<tr><td align="center" class="fd-outer" style="padding:32px 12px 40px;">
<!--[if mso]><table role="presentation" width="600" align="center" cellpadding="0" cellspacing="0" border="0"><tr><td><![endif]-->
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:600px;margin:0 auto;">
<tr><td style="border:3px solid {{Outline}};border-bottom-width:8px;border-radius:28px;background:{{Cream}};">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
""");
            html.Append(Header(v, origin));
            html.Append(Hero(v, origin));
            html.Append(Lawn());
            html.Append(Card(v, origin));
            html.Append(Footer(v));
            html.Append("""
</table>
</td></tr>
</table>
<!--[if mso]></td></tr></table><![endif]-->
</td></tr>
</table>
</div>
</body>
</html>
""");
            return html.ToString();
        }

        /// <summary>
        /// Trois blocs <c>&lt;style&gt;</c> indépendants (polices, base et mobile, mode sombre) :
        /// un client qui rejette un bloc entier (Gmail) garde les autres.
        /// </summary>
        private static string Head(EmailView v, string? origin)
        {
            StringBuilder fonts = new();
            if (origin is not null)
            {
                fonts.Append("<style>\n@media screen {\n");
                foreach ((string family, string file, string weights) in WebFonts)
                {
                    foreach ((string subset, string range) in new[] { ("latin-ext", LatinExtRange), ("latin", LatinRange) })
                    {
                        fonts.Append($$"""
  @font-face { font-family: '{{family}}'; font-style: normal; font-weight: {{weights}}; font-display: swap; src: url('{{origin}}/assets/fonts/{{file}}-{{subset}}.woff2') format('woff2'); unicode-range: {{range}}; }

""");
                    }
                }
                fonts.Append("}\n</style>\n");
            }

            return $$"""
<!DOCTYPE html>
<html lang="{{E(v.Lang)}}" dir="ltr" xmlns="http://www.w3.org/1999/xhtml" xmlns:v="urn:schemas-microsoft-com:vml" xmlns:o="urn:schemas-microsoft-com:office:office">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="X-UA-Compatible" content="IE=edge">
<meta name="x-apple-disable-message-reformatting">
<meta name="format-detection" content="telephone=no, date=no, address=no, email=no, url=no">
<meta name="color-scheme" content="light dark">
<meta name="supported-color-schemes" content="light dark">
<title>{{E(v.Subject)}}</title>
<!--[if mso]><noscript><xml><o:OfficeDocumentSettings><o:PixelsPerInch>96</o:PixelsPerInch></o:OfficeDocumentSettings></xml></noscript><![endif]-->
<!--[if mso]><style>table, td, div, p, a, span, h1 { font-family: 'Segoe UI', Arial, sans-serif !important; }</style><![endif]-->
{{fonts}}<style>
:root { color-scheme: light dark; supported-color-schemes: light dark; }
table { mso-table-lspace: 0; mso-table-rspace: 0; }
img { border: 0; outline: none; text-decoration: none; -ms-interpolation-mode: bicubic; }
a[x-apple-data-detectors] { color: inherit !important; text-decoration: none !important; }
@media only screen and (max-width: 620px) {
  .fd-outer { padding: 12px 8px 24px !important; }
  .fd-pad { padding-left: 22px !important; padding-right: 22px !important; }
  .fd-hero-copy, .fd-hero-art { display: block !important; width: 100% !important; max-width: 100% !important; }
  .fd-hero-copy { text-align: center !important; padding-bottom: 12px !important; }
  .fd-title { font-size: 32px !important; line-height: 36px !important; }
  .fd-btn { width: 100% !important; }
  .fd-btn a { display: block !important; }
}
</style>
<style>
@media (prefers-color-scheme: dark) {
  .fd-page { background: #1e2240 !important; }
  .fd-hero { background: #2a2f55 !important; background-image: linear-gradient(180deg, #2a2f55, #1e2240) !important; }
  .fd-title { color: {{Cream}} !important; text-shadow: 0 3px 0 {{Outline}} !important; }
  .fd-lead { color: {{SunGlow}} !important; }
  .fd-card { background: #2f3560 !important; }
  .fd-ink { color: {{Cream}} !important; }
  .fd-muted { color: #c9cde0 !important; }
  .fd-sunk { background: #21264a !important; border-color: {{WoodTan}} !important; color: {{Cream}} !important; }
  .fd-url { color: {{SunCore}} !important; }
  .fd-chip { background: #3a3550 !important; border-color: {{Sun}} !important; color: {{SunGlow}} !important; }
  .fd-notice { background: #21264a !important; border-color: {{WoodTan}} !important; }
}
</style>
</head>

""";
        }

        private static string Header(EmailView v, string? origin)
        {
            string logo = Img(origin, EmailAssets.Logo, "display:inline-block;vertical-align:middle;border:0;margin-right:10px;");
            return $$"""
<tr><td class="fd-pad" bgcolor="{{Wood}}" style="background:{{Wood}};background-image:linear-gradient(180deg,{{WoodLight}},{{Wood}} 70%,{{WoodDark}});border-bottom:4px solid {{Outline}};border-radius:25px 25px 0 0;padding:14px 28px;">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr>
<td valign="middle" style="font-family:{{FontDisplay}};font-size:24px;line-height:30px;letter-spacing:1px;">
<a href="{{E(v.Footer.HomeUrl)}}" target="_blank" style="text-decoration:none;color:{{Cream}};">{{logo}}<span style="vertical-align:middle;color:{{Cream}};">FUSION</span> <span style="vertical-align:middle;color:{{Sun}};">DOCS</span></a>
</td>
</tr></table>
</td></tr>

""";
        }

        private static string Hero(EmailView v, string? origin)
        {
            EmailImage art = v.Art;
            string mascot = Img(origin, art, $"display:block;margin:0 auto;width:{art.Width}px;max-width:100%;height:auto;border:0;");
            return $$"""
<tr><td class="fd-hero fd-pad" bgcolor="{{SkyMid}}" style="background:{{SkyMid}};background-image:linear-gradient(180deg,{{SkyTop}} 0%,{{SkyBottom}} 100%);padding:30px 32px 0;font-size:0;text-align:left;">
<!--[if mso]><table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr><td width="336" valign="bottom" style="padding-bottom:26px;"><![endif]-->
<div class="fd-hero-copy" style="display:inline-block;width:100%;max-width:336px;vertical-align:bottom;padding-bottom:26px;text-align:left;font-size:16px;">
<span style="display:inline-block;font-family:{{FontHead}};font-size:12px;line-height:16px;font-weight:700;letter-spacing:1.5px;text-transform:uppercase;color:{{LeafDeep}};background:{{SunGlow}};border:2px solid {{Outline}};border-bottom-width:4px;border-radius:999px;padding:5px 14px;">{{E(v.Kicker)}}</span>
<h1 class="fd-title" style="margin:16px 0 0;font-family:{{FontDisplay}};font-size:40px;line-height:44px;font-weight:900;letter-spacing:.5px;text-transform:uppercase;color:{{InkStrong}};text-shadow:0 3px 0 {{Cream}};">{{E(v.Title)}}</h1>
<p class="fd-lead" style="margin:10px 0 0;font-family:{{FontHead}};font-size:18px;line-height:25px;font-weight:700;color:{{LeafDeep}};">{{E(v.Lead)}}</p>
</div>
<!--[if mso]></td><td width="194" valign="bottom" align="center"><![endif]-->
<div class="fd-hero-art" style="display:inline-block;width:100%;max-width:194px;vertical-align:bottom;text-align:center;font-size:0;line-height:0;">{{mascot}}</div>
<!--[if mso]></td></tr></table><![endif]-->
</td></tr>

""";
        }

        /// <summary>Liseré de pelouse en damier (<c>--grad-lawn</c>), en cellules pleines.</summary>
        private static string Lawn()
        {
            StringBuilder tiles = new();
            string width = (100.0 / LawnTiles).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < LawnTiles; i++)
            {
                string color = i % 2 == 0 ? LawnLight : LawnDark;
                tiles.Append($"""<td width="{width}%" height="14" bgcolor="{color}" style="background:{color};height:14px;font-size:0;line-height:0;">&nbsp;</td>""");
            }
            return $$"""
<tr><td style="border-top:3px solid {{Leaf}};border-bottom:3px solid {{Outline}};font-size:0;line-height:0;">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr>{{tiles}}</tr></table>
</td></tr>

""";
        }

        private static string Card(EmailView v, string? origin)
        {
            StringBuilder body = new();
            if (v.Greeting is not null)
                body.Append($"""<p class="fd-ink" style="margin:0 0 14px;font-family:{FontHead};font-size:21px;line-height:28px;font-weight:700;color:{InkStrong};">{E(v.Greeting)}</p>""").Append('\n');

            foreach (string paragraph in v.Paragraphs)
                body.Append($"""<p class="fd-ink" style="margin:0 0 14px;font-family:{FontBody};font-size:16px;line-height:26px;color:{Ink};">{E(paragraph)}</p>""").Append('\n');

            if (v.Facts.Count > 0)
                body.Append(Facts(v.Facts));

            if (v.Quote is not null)
                body.Append(Quote(v.Quote));

            if (v.Action is not null)
                body.Append(Action(v.Action, origin));

            if (v.Notice is not null)
                body.Append(Notice(v.Notice, origin));

            return $$"""
<tr><td class="fd-card fd-pad" bgcolor="{{Cream}}" style="background:{{Cream}};padding:34px 40px 36px;text-align:left;">
{{body}}</td></tr>

""";
        }

        private static string Facts(IReadOnlyList<EmailFact> facts)
        {
            StringBuilder rows = new();
            for (int i = 0; i < facts.Count; i++)
            {
                string separator = i < facts.Count - 1 ? $"border-bottom:1px solid {ParchmentDeep};" : string.Empty;
                rows.Append($$"""
<tr>
<td class="fd-muted" valign="top" width="112" style="{{separator}}padding:11px 12px 11px 16px;font-family:{{FontHead}};font-size:12px;line-height:20px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:{{InkMuted}};">{{E(facts[i].Label)}}</td>
<td class="fd-ink" valign="top" style="{{separator}}padding:11px 16px 11px 4px;font-family:{{FontBody}};font-size:15px;line-height:20px;color:{{InkStrong}};word-break:break-word;">{{E(facts[i].Value)}}</td>
</tr>
""");
            }
            return $$"""
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" class="fd-sunk" bgcolor="{{Parchment}}" style="margin:6px 0 18px;background:{{Parchment}};border:2px solid {{WoodTan}};border-radius:14px;border-collapse:separate;">
{{rows}}</table>

""";
        }

        private static string Quote(string quote)
        {
            string lines = E(quote.Replace("\r\n", "\n")).Replace("\n", "<br/>");
            return $$"""
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 8px;">
<tr><td class="fd-sunk" bgcolor="{{Parchment}}" style="background:{{Parchment}};border-left:6px solid {{Leaf}};border-radius:12px;padding:14px 18px;font-family:{{FontBody}};font-size:15px;line-height:24px;color:{{Ink}};word-break:break-word;">{{lines}}</td></tr>
</table>

""";
        }

        private static string Action(EmailAction action, string? origin)
        {
            string href = E(action.Url);
            string validity = action.Validity is not { } validityText
                ? string.Empty
                : $$"""
<table role="presentation" cellpadding="0" cellspacing="0" border="0" align="center" style="margin:16px auto 0;">
<tr><td class="fd-chip" bgcolor="{{TipBg}}" style="background:{{TipBg}};border:2px solid {{GoldFusion}};border-radius:999px;padding:5px 14px 5px 10px;font-family:{{FontHead}};font-size:13px;line-height:20px;font-weight:700;color:{{InkGold}};">{{Img(origin, EmailAssets.Sun, "display:inline-block;vertical-align:middle;border:0;margin-right:6px;")}}<span style="vertical-align:middle;">{{E(validityText)}}</span></td></tr>
</table>
""";

            return $$"""
<table role="presentation" cellpadding="0" cellspacing="0" border="0" align="center" class="fd-btn" style="margin:26px auto 0;">
<tr><td align="center" bgcolor="{{Sun}}" style="background:{{Sun}};background-image:linear-gradient(180deg,{{SunCore}},{{Sun}} 55%,{{SunDeep}});border:3px solid {{Outline}};border-bottom-width:6px;border-radius:18px;mso-padding-alt:16px 34px;">
<a href="{{href}}" target="_blank" rel="noopener" style="display:inline-block;padding:16px 34px;font-family:{{FontHead}};font-size:18px;line-height:22px;font-weight:700;color:{{Outline}};text-decoration:none;border-radius:15px;">{{E(action.Label)}}</a>
</td></tr>
</table>
{{validity}}
<p class="fd-muted" style="margin:30px 0 8px;font-family:{{FontBody}};font-size:13px;line-height:20px;color:{{InkMuted}};">{{E(action.FallbackHint)}}</p>
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
<tr><td class="fd-sunk" bgcolor="{{Parchment}}" style="background:{{Parchment}};border:2px dashed {{WoodTan}};border-radius:12px;padding:12px 14px;font-family:{{FontMono}};font-size:12px;line-height:18px;color:{{LeafDeep}};word-break:break-all;"><a class="fd-url" href="{{href}}" target="_blank" rel="noopener" style="color:{{LeafDeep}};text-decoration:underline;word-break:break-all;">{{href}}</a></td></tr>
</table>

""";
        }

        private static string Notice(EmailNotice notice, string? origin)
        {
            string icon = Img(origin, notice.Icon, "display:block;border:0;");
            string iconCell = icon.Length == 0
                ? string.Empty
                : $"""<td width="{notice.Icon.Width}" valign="top" style="width:{notice.Icon.Width}px;padding:2px 12px 0 0;">{icon}</td>""";
            return $$"""
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top:26px;">
<tr><td class="fd-notice" bgcolor="{{ParchmentDeep}}" style="background:{{ParchmentDeep}};border:2px solid {{Wood}};border-left-width:6px;border-radius:14px;padding:14px 16px;">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr>{{iconCell}}<td class="fd-ink" valign="top" style="font-family:{{FontBody}};font-size:14px;line-height:21px;color:{{Ink}};">{{E(notice.Text)}}</td></tr></table>
</td></tr>
</table>

""";
        }

        private static string Footer(EmailView v)
        {
            EmailFooter footer = v.Footer;
            string? host = Uri.TryCreate(footer.HomeUrl, UriKind.Absolute, out Uri? home) ? home.Host : null;
            string homeLink = host is null
                ? string.Empty
                : $"""<p style="margin:10px 0 0;font-family:{FontHead};font-size:13px;line-height:18px;font-weight:700;"><a href="{E(footer.HomeUrl)}" target="_blank" style="color:{SunCore};text-decoration:underline;">{E(host)}</a></p>""";
            return $$"""
<tr><td class="fd-pad" bgcolor="{{WoodDark}}" style="background:{{WoodDark}};background-image:linear-gradient(180deg,{{Wood}},{{WoodDark}});border-top:4px solid {{Outline}};border-radius:0 0 20px 20px;padding:24px 40px 26px;text-align:center;">
<p style="margin:0;font-family:{{FontDisplay}};font-size:18px;line-height:22px;letter-spacing:1px;color:{{Cream}};">FUSION <span style="color:{{Sun}};">DOCS</span></p>
<p style="margin:8px 0 0;font-family:{{FontBody}};font-size:13px;line-height:19px;color:{{InkOnWoodMuted}};">{{E(footer.Tagline)}}</p>
{{homeLink}}
<p style="margin:16px 0 0;font-family:{{FontBody}};font-size:12px;line-height:18px;color:{{InkOnWoodSoft}};">{{E(footer.Note)}}</p>
<p style="margin:6px 0 0;font-family:{{FontBody}};font-size:12px;line-height:18px;color:{{InkOnWoodSoft}};">{{E(footer.Copyright)}}</p>
</td></tr>

""";
        }

        /// <summary>Partie texte : mêmes contenus, liens en clair, fins de ligne « \n ».</summary>
        private static string Text(EmailView v)
        {
            List<string> blocks = [$"FUSION DOCS · {v.Kicker}", $"{v.Title}\n{v.Lead}"];
            if (v.Greeting is not null)
                blocks.Add(v.Greeting);
            blocks.AddRange(v.Paragraphs);
            if (v.Facts.Count > 0)
                blocks.Add(string.Join('\n', v.Facts.Select(f => $"{f.Label} : {f.Value}")));
            if (v.Quote is not null)
                blocks.Add(v.Quote.Replace("\r\n", "\n"));
            if (v.Action is not null)
                blocks.Add(v.Action.Validity is null
                    ? $"{v.Action.Label}\n{v.Action.Url}"
                    : $"{v.Action.Label}\n{v.Action.Url}\n{v.Action.Validity}");
            if (v.Notice is not null)
                blocks.Add(v.Notice.Text);
            blocks.Add($"--\nFusion Docs · {v.Footer.HomeUrl}\n{v.Footer.Tagline}\n{v.Footer.Note}\n{v.Footer.Copyright}");
            return string.Join("\n\n", blocks);
        }
    }
}
