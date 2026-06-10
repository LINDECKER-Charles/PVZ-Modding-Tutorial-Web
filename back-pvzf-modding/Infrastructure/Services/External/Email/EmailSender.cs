using System.Diagnostics.CodeAnalysis;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    /// <summary>
    /// Envoi SMTP réel via MailKit. Exclu de la couverture : la méthode est de l'I/O réseau pur
    /// (connexion, auth, envoi) sans logique métier propre — la composition des emails est testée
    /// via <c>EmailFormateur</c>, et abstraire <c>SmtpClient</c> uniquement pour la métrique de
    /// couverture n'apporterait aucune garantie supplémentaire (le comportement dépend du serveur).
    /// </summary>
    [ExcludeFromCodeCoverage]
    public class EmailSender : IMailSender
    {
        private readonly IConfiguration _config;
        private readonly ILogger<EmailSender> _logger;

        public EmailSender(IConfiguration config, ILogger<EmailSender> logger)
        {
            _config = config;
            _logger = logger;
        }

        public async Task<bool> SendEmailAsync(string to, string subject, string htmlMessage)
        {
            try
            {
                var settings = _config.GetSection("EmailSettings");

                string host = settings["Host"] ?? throw new InvalidOperationException("EmailSettings:Host manquant");
                string username = settings["Username"] ?? throw new InvalidOperationException("EmailSettings:Username manquant");
                string password = settings["Password"] ?? throw new InvalidOperationException("EmailSettings:Password manquant");
                int port = int.Parse(settings["Port"] ?? throw new InvalidOperationException("EmailSettings:Port manquant"));
                bool useSsl = bool.Parse(settings["UseSSL"] ?? throw new InvalidOperationException("EmailSettings:UseSSL manquant"));

                var message = new MimeMessage();
                message.From.Add(new MailboxAddress("DevMate", username));
                message.To.Add(new MailboxAddress("", to));
                message.Subject = subject;
                message.Body = new TextPart("html") { Text = htmlMessage };

                using var client = new SmtpClient();

                // useSsl=true → chiffrement requis : SSL implicite sur 465, STARTTLS ailleurs (587).
                // useSsl=false → STARTTLS opportuniste (jamais d'identifiants en clair si le serveur le propose).
                var secureOption = useSsl
                    ? (port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls)
                    : SecureSocketOptions.StartTlsWhenAvailable;

                await client.ConnectAsync(host, port, secureOption);
                await client.AuthenticateAsync(username, password);
                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                _logger.LogInformation("Email sent to {Recipient}", to);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Email sending failed for recipient: {Recipient}", to);
                return false;
            }
        }
    }
}
