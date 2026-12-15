using System.Text;
using MimeKit;
using MimeKit.Utils;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    /// <summary>
    /// Compose le <see cref="MimeMessage"/> d'un <see cref="OutgoingEmail"/> : expéditeur imposé
    /// par la configuration, adresses strictement validées (une seule boîte nue, sans nom
    /// affiché ni caractère de contrôle), en-têtes texte assainis contre l'injection CR/LF,
    /// corps multipart/alternative texte + HTML.
    /// </summary>
    public static class EmailMessageBuilder
    {
        private static readonly ParserOptions StrictAddressParser = new()
        {
            AddressParserComplianceMode = RfcComplianceMode.Strict,
            AllowAddressesWithoutDomain = false,
            AllowUnquotedCommasInAddresses = false
        };

        /// <exception cref="ArgumentException">Adresse expéditrice, destinataire ou Reply-To invalide.</exception>
        public static MimeMessage Build(EmailSettings settings, OutgoingEmail email)
        {
            MailboxAddress sender = ParseMailbox(settings.FromAddress, nameof(settings.FromAddress));
            sender.Name = SanitizeHeaderText(settings.FromName);

            MimeMessage message = new();
            message.From.Add(sender);
            message.To.Add(ParseMailbox(email.To, nameof(email.To)));
            if (!string.IsNullOrWhiteSpace(email.ReplyTo))
                message.ReplyTo.Add(ParseMailbox(email.ReplyTo, nameof(email.ReplyTo)));

            message.Subject = SanitizeHeaderText(email.Subject);
            // Message-Id au domaine de l'expéditeur plutôt qu'au nom d'hôte du conteneur.
            message.MessageId = MimeUtils.GenerateMessageId(sender.Domain);
            message.Body = new BodyBuilder
            {
                TextBody = string.IsNullOrWhiteSpace(email.TextBody)
                    ? EmailPlainText.FromHtml(email.HtmlBody)
                    : email.TextBody,
                HtmlBody = email.HtmlBody
            }.ToMessageBody();

            return message;
        }

        public static bool IsValidMailbox(string? value) => TryParseMailbox(value, out _);

        private static MailboxAddress ParseMailbox(string? value, string field) =>
            TryParseMailbox(value, out MailboxAddress? mailbox)
                ? mailbox
                : throw new ArgumentException($"Adresse e-mail invalide ({field}).", field);

        private static bool TryParseMailbox(string? value, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out MailboxAddress? mailbox)
        {
            mailbox = null;
            if (string.IsNullOrWhiteSpace(value) || value.Any(IsLineOrControl))
                return false;

            string candidate = value.Trim();
            // Une boîte nue uniquement : ni nom affiché, ni forme <…>, ni route, ni groupe, ni
            // liste. Pas de comparaison de chaînes : MimeKit décode les domaines punycode.
            if (candidate.Contains('<')
                || !InternetAddressList.TryParse(StrictAddressParser, candidate, out InternetAddressList? list)
                || list.Count != 1
                || list[0] is not MailboxAddress parsed
                || !string.IsNullOrEmpty(parsed.Name)
                || parsed.Route.Count > 0
                || string.IsNullOrEmpty(parsed.Domain))
                return false;

            mailbox = parsed;
            return true;
        }

        /// <summary>Remplace tout caractère de contrôle ou de fin de ligne par une espace.</summary>
        public static string SanitizeHeaderText(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            StringBuilder builder = new(value.Length);
            bool previousWasSpace = false;
            foreach (char c in value)
            {
                bool isSpace = char.IsWhiteSpace(c) || IsLineOrControl(c);
                if (isSpace && previousWasSpace)
                    continue;
                builder.Append(isSpace ? ' ' : c);
                previousWasSpace = isSpace;
            }
            return builder.ToString().Trim();
        }

        private static bool IsLineOrControl(char c) => char.IsControl(c) || c is '\u2028' or '\u2029';
    }
}
