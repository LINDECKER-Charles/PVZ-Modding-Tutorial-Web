using System.Net;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    public class EmailFormateur
    {
        public static EmailContent FormateResetPasswordEmail(string appName, string baseUrl, User user, string plainToken, string? language)
        {
            string lang = SupportedLanguages.Canonical(language) ?? SupportedLanguages.Default;
            string subject = appName + " - Réinitialisation de mot de passe";
            string verifyLink = $"{baseUrl}/{lang}/reset?token={WebUtility.UrlEncode(plainToken)}";
            string safeHref = WebUtility.HtmlEncode(verifyLink);
            string safeEmail = WebUtility.HtmlEncode(user.Email);

            string content = $"Bonjour {safeEmail},<br/><br/>Reset votre mot de passe en cliquant sur le lien suivant : <a href=\"{safeHref}\">Réinitialiser mon mot de passe</a><br/><br/>Merci!";
            return new EmailContent(subject, content);
        }

        public static EmailContent FormateVerificationEmail(string appName, string baseUrl, User user, string plainToken, string? language)
        {
            string lang = SupportedLanguages.Canonical(language) ?? SupportedLanguages.Default;
            string subject = appName + " - Vérification de votre compte";
            string verifyLink = $"{baseUrl}/{lang}/verify?token={WebUtility.UrlEncode(plainToken)}";
            string safeHref = WebUtility.HtmlEncode(verifyLink);
            string safeEmail = WebUtility.HtmlEncode(user.Email);

            string content = $"Bonjour {safeEmail},<br/><br/>Vérifiez votre compte en cliquant sur le lien suivant : <a href=\"{safeHref}\">Vérifier mon compte</a><br/><br/>Merci!";
            return new EmailContent(subject, content);
        }

        /// <summary>
        /// Notification aux admins d'une nouvelle demande de contact (feature 21).
        /// Contenu neutre et factuel ; tout texte fourni par le visiteur est HTML-encodé.
        /// </summary>
        public static EmailContent FormateContactNotificationEmail(
            string appName,
            ContactRequestType type,
            string visitorEmail,
            string requestSubject,
            string message,
            DateTime createdAtUtc)
        {
            string typeLabel = type == ContactRequestType.Problem ? "Signalement de problème" : "Retour (feedback)";
            string subject = $"{appName} - Nouvelle demande de contact ({typeLabel})";

            string safeEmail = WebUtility.HtmlEncode(visitorEmail);
            string safeSubject = WebUtility.HtmlEncode(requestSubject);
            // Les retours à la ligne du message sont préservés en <br/> APRÈS encodage.
            string safeMessage = WebUtility.HtmlEncode(message).Replace("\n", "<br/>");

            string content =
                $"Nouvelle demande de contact reçue sur {WebUtility.HtmlEncode(appName)}.<br/><br/>" +
                $"Type : {typeLabel}<br/>" +
                $"Email : {safeEmail}<br/>" +
                $"Date (UTC) : {createdAtUtc:yyyy-MM-dd HH:mm}<br/>" +
                $"Sujet : {safeSubject}<br/><br/>" +
                $"Message :<br/>{safeMessage}<br/><br/>" +
                "La demande est consultable dans le panneau d'administration.";

            return new EmailContent(subject, content);
        }
    }
}
