using System.Net;
using BoilerplateJWT.API_Layer.Dtos.Users;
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
    }
}
