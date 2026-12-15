using System.Globalization;
using System.Net;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.External.Email.Templates;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    /// <summary>
    /// Compose les e-mails transactionnels : textes de <see cref="EmailCopy"/> (langue du
    /// compte, repli <see cref="SupportedLanguages.Default"/>) mis en page par
    /// <see cref="EmailLayout"/>, qui produit HTML et partie texte.
    /// </summary>
    public static class EmailFormateur
    {
        public static EmailContent FormateResetPasswordEmail(string appName, string baseUrl, User user, string plainToken, string? language)
        {
            string lang = CanonicalLanguage(language);
            LanguageCopy copy = EmailCopy.For(lang);
            string link = $"{baseUrl}/{lang}/reset{LinkTokenFragment(plainToken)}";
            return EmailLayout.Render(AccountEmail(appName, baseUrl, lang, copy, copy.Reset, user, link, ResetToken.Lifetime, EmailAssets.MascotteThinking));
        }

        public static EmailContent FormateVerificationEmail(string appName, string baseUrl, User user, string plainToken, string? language)
        {
            string lang = CanonicalLanguage(language);
            LanguageCopy copy = EmailCopy.For(lang);
            string link = $"{baseUrl}/{lang}/verify{LinkTokenFragment(plainToken)}";
            return EmailLayout.Render(AccountEmail(appName, baseUrl, lang, copy, copy.Verification, user, link, VerificationToken.Lifetime, EmailAssets.MascotteProtips));
        }

        /// <summary>
        /// Notification aux admins d'une nouvelle demande de contact (feature 21).
        /// E-mail interne (équipe) : reste volontairement en français. Tout texte fourni par le
        /// visiteur est encodé par le gabarit ; ses retours à la ligne sont conservés.
        /// </summary>
        public static EmailContent FormateContactNotificationEmail(
            string appName,
            string baseUrl,
            ContactRequestType type,
            string visitorEmail,
            string requestSubject,
            string message,
            DateTime createdAtUtc)
        {
            const string lang = "fr";
            bool isProblem = type == ContactRequestType.Problem;
            string typeLabel = isProblem ? "Signalement de problème" : "Retour (feedback)";
            CommonCopy common = EmailCopy.For(lang).Common;

            EmailView view = new()
            {
                Lang = lang,
                BaseUrl = baseUrl,
                Subject = $"{appName} - Nouvelle demande de contact ({typeLabel})",
                Preheader = $"{typeLabel} · {requestSubject}",
                Kicker = "Notification équipe",
                Title = "Nouvelle demande de contact",
                Lead = typeLabel,
                Art = isProblem ? EmailAssets.MascotteWarning : EmailAssets.MascotteProtips,
                Paragraphs = [$"Nouvelle demande de contact reçue sur {appName}."],
                Facts =
                [
                    new EmailFact("Type", typeLabel),
                    new EmailFact("Email", visitorEmail),
                    new EmailFact("Date (UTC)", createdAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)),
                    new EmailFact("Sujet", requestSubject),
                ],
                Quote = message,
                // Sans origine absolue, un bouton relatif ne mènerait nulle part depuis un client mail.
                Action = EmailLayout.AbsoluteOrigin(baseUrl) is { } origin
                    ? new EmailAction("Ouvrir les demandes de contact", $"{origin}/{lang}/admin/contact", null, common.FallbackHint)
                    : null,
                Footer = Footer(baseUrl, lang, common,
                    "Notification interne\u00A0: la demande est consultable dans le panneau d'administration."),
            };
            return EmailLayout.Render(view);
        }

        private static EmailView AccountEmail(
            string appName,
            string baseUrl,
            string lang,
            LanguageCopy copy,
            MessageCopy message,
            User user,
            string link,
            TimeSpan lifetime,
            EmailImage art)
        {
            CommonCopy common = copy.Common;
            string? username = user.Username?.Trim();
            return new EmailView
            {
                Lang = lang,
                BaseUrl = baseUrl,
                Subject = $"{appName} - {message.Subject}",
                Preheader = message.Preheader,
                Kicker = message.Kicker,
                Title = message.Title,
                Lead = message.Lead,
                Art = art,
                Greeting = string.IsNullOrEmpty(username) ? common.GreetingAnonymous : Fill(common.Greeting, username),
                Paragraphs = message.Body,
                Action = new EmailAction(message.Action, link, Fill(common.Validity, (int)lifetime.TotalMinutes), common.FallbackHint),
                Notice = new EmailNotice(EmailAssets.Lock, message.Notice),
                Footer = Footer(baseUrl, lang, common, Fill(common.Note, user.Email)),
            };
        }

        private static EmailFooter Footer(string baseUrl, string lang, CommonCopy common, string note) =>
            new($"{baseUrl}/{lang}", common.Tagline, note, Fill(common.Copyright, DateTime.UtcNow.Year));

        private static string Fill(string template, object value) =>
            string.Format(CultureInfo.InvariantCulture, template, value);

        private static string CanonicalLanguage(string? language) =>
            SupportedLanguages.Canonical(language) ?? SupportedLanguages.Default;

        /// <summary>
        /// Jeton à usage unique porté par le fragment (<c>#token=…</c>) : le navigateur ne l'envoie
        /// jamais au serveur, il n'apparaît donc ni dans les journaux (nginx, edge, application) ni
        /// dans l'en-tête Referer.
        /// </summary>
        private static string LinkTokenFragment(string plainToken) =>
            $"#token={WebUtility.UrlEncode(plainToken)}";
    }
}
