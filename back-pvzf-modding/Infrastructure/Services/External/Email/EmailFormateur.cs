using System.Net;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    public class EmailFormateur
    {
        /// <summary>
        /// Gabarit localisé d'un email transactionnel destiné à l'utilisateur final.
        /// {0} = email du destinataire (HTML-encodé), {1} = href du lien (HTML-encodé).
        /// </summary>
        private sealed record EmailTemplate(string Subject, string Body);

        private static readonly IReadOnlyDictionary<string, EmailTemplate> ResetPasswordTemplates =
            new Dictionary<string, EmailTemplate>(StringComparer.OrdinalIgnoreCase)
            {
                ["en"] = new("Password reset",
                    "Hello {0},<br/><br/>Reset your password by clicking the following link: <a href=\"{1}\">Reset my password</a><br/><br/>Thank you!"),
                ["fr"] = new("Réinitialisation de mot de passe",
                    "Bonjour {0},<br/><br/>Réinitialisez votre mot de passe en cliquant sur le lien suivant : <a href=\"{1}\">Réinitialiser mon mot de passe</a><br/><br/>Merci !"),
                ["es"] = new("Restablecimiento de contraseña",
                    "Hola {0},<br/><br/>Restablece tu contraseña haciendo clic en el siguiente enlace: <a href=\"{1}\">Restablecer mi contraseña</a><br/><br/>¡Gracias!"),
                ["ja"] = new("パスワードの再設定",
                    "{0} 様<br/><br/>次のリンクをクリックしてパスワードを再設定してください：<a href=\"{1}\">パスワードを再設定する</a><br/><br/>よろしくお願いいたします。"),
                ["ko"] = new("비밀번호 재설정",
                    "안녕하세요 {0}님,<br/><br/>다음 링크를 클릭하여 비밀번호를 재설정하세요: <a href=\"{1}\">비밀번호 재설정</a><br/><br/>감사합니다!"),
                ["uk"] = new("Скидання пароля",
                    "Вітаємо, {0}!<br/><br/>Скиньте пароль, перейшовши за посиланням: <a href=\"{1}\">Скинути пароль</a><br/><br/>Дякуємо!"),
                ["vi"] = new("Đặt lại mật khẩu",
                    "Xin chào {0},<br/><br/>Đặt lại mật khẩu của bạn bằng cách nhấp vào liên kết sau: <a href=\"{1}\">Đặt lại mật khẩu</a><br/><br/>Cảm ơn bạn!"),
                ["zh-Hans"] = new("重置密码",
                    "您好 {0}，<br/><br/>请点击以下链接重置您的密码：<a href=\"{1}\">重置我的密码</a><br/><br/>谢谢！"),
            };

        private static readonly IReadOnlyDictionary<string, EmailTemplate> VerificationTemplates =
            new Dictionary<string, EmailTemplate>(StringComparer.OrdinalIgnoreCase)
            {
                ["en"] = new("Account verification",
                    "Hello {0},<br/><br/>Verify your account by clicking the following link: <a href=\"{1}\">Verify my account</a><br/><br/>Thank you!"),
                ["fr"] = new("Vérification de votre compte",
                    "Bonjour {0},<br/><br/>Vérifiez votre compte en cliquant sur le lien suivant : <a href=\"{1}\">Vérifier mon compte</a><br/><br/>Merci !"),
                ["es"] = new("Verificación de tu cuenta",
                    "Hola {0},<br/><br/>Verifica tu cuenta haciendo clic en el siguiente enlace: <a href=\"{1}\">Verificar mi cuenta</a><br/><br/>¡Gracias!"),
                ["ja"] = new("アカウントの確認",
                    "{0} 様<br/><br/>次のリンクをクリックしてアカウントを確認してください：<a href=\"{1}\">アカウントを確認する</a><br/><br/>よろしくお願いいたします。"),
                ["ko"] = new("계정 확인",
                    "안녕하세요 {0}님,<br/><br/>다음 링크를 클릭하여 계정을 확인하세요: <a href=\"{1}\">계정 확인</a><br/><br/>감사합니다!"),
                ["uk"] = new("Підтвердження облікового запису",
                    "Вітаємо, {0}!<br/><br/>Підтвердьте свій обліковий запис, перейшовши за посиланням: <a href=\"{1}\">Підтвердити обліковий запис</a><br/><br/>Дякуємо!"),
                ["vi"] = new("Xác minh tài khoản",
                    "Xin chào {0},<br/><br/>Xác minh tài khoản của bạn bằng cách nhấp vào liên kết sau: <a href=\"{1}\">Xác minh tài khoản</a><br/><br/>Cảm ơn bạn!"),
                ["zh-Hans"] = new("账户验证",
                    "您好 {0}，<br/><br/>请点击以下链接验证您的账户：<a href=\"{1}\">验证我的账户</a><br/><br/>谢谢！"),
            };

        private static EmailContent Build(
            IReadOnlyDictionary<string, EmailTemplate> templates,
            string appName,
            string lang,
            string email,
            string href)
        {
            EmailTemplate template = templates.TryGetValue(lang, out EmailTemplate? found)
                ? found
                : templates[SupportedLanguages.Default];

            string safeEmail = WebUtility.HtmlEncode(email);
            string safeHref = WebUtility.HtmlEncode(href);
            return new EmailContent(
                $"{appName} - {template.Subject}",
                string.Format(template.Body, safeEmail, safeHref));
        }

        public static EmailContent FormateResetPasswordEmail(string appName, string baseUrl, User user, string plainToken, string? language)
        {
            string lang = SupportedLanguages.Canonical(language) ?? SupportedLanguages.Default;
            string verifyLink = $"{baseUrl}/{lang}/reset{LinkTokenFragment(plainToken)}";
            return Build(ResetPasswordTemplates, appName, lang, user.Email, verifyLink);
        }

        public static EmailContent FormateVerificationEmail(string appName, string baseUrl, User user, string plainToken, string? language)
        {
            string lang = SupportedLanguages.Canonical(language) ?? SupportedLanguages.Default;
            string verifyLink = $"{baseUrl}/{lang}/verify{LinkTokenFragment(plainToken)}";
            return Build(VerificationTemplates, appName, lang, user.Email, verifyLink);
        }

        /// <summary>
        /// Jeton à usage unique porté par le fragment (<c>#token=…</c>) : le navigateur ne l'envoie
        /// jamais au serveur, il n'apparaît donc ni dans les journaux (nginx, edge, application) ni
        /// dans l'en-tête Referer.
        /// </summary>
        private static string LinkTokenFragment(string plainToken) =>
            $"#token={WebUtility.UrlEncode(plainToken)}";

        /// <summary>
        /// Notification aux admins d'une nouvelle demande de contact (feature 21).
        /// Email interne (équipe) : reste volontairement en français.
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
