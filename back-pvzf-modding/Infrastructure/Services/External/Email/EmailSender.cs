using MailKit.Net.Smtp;
using MimeKit;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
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

                await client.ConnectAsync(host, port, useSsl);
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
