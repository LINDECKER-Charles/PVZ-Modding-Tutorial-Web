using System.Diagnostics.CodeAnalysis;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    /// <summary>
    /// Envoi SMTP réel via MailKit. Exclu de la couverture : il ne reste ici que l'I/O réseau
    /// (connexion, authentification, envoi). La configuration (<see cref="EmailSettings"/>), la
    /// composition (<see cref="EmailMessageBuilder"/>, <see cref="EmailFormateur"/>) et le choix
    /// du mode TLS sont testés à part.
    /// Pas de nouvelle tentative : un échec après DATA peut avoir été délivré.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class EmailSender : IMailSender
    {
        private readonly IOptions<EmailSettings> _options;
        private readonly ILogger<EmailSender> _logger;

        public EmailSender(IOptions<EmailSettings> options, ILogger<EmailSender> logger)
        {
            _options = options;
            _logger = logger;
        }

        public async Task<bool> SendEmailAsync(OutgoingEmail email, CancellationToken ct = default)
        {
            if (!TryPrepare(email, out EmailSettings? settings, out MimeMessage? message))
                return false;

            using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));

            using SmtpClient client = new() { Timeout = (int)TimeSpan.FromSeconds(settings.TimeoutSeconds).TotalMilliseconds };
            try
            {
                await client.ConnectAsync(settings.Host, settings.Port, settings.SocketOptions, deadline.Token);
                if (!client.IsSecure)
                    throw new InvalidOperationException("Canal SMTP non chiffré : authentification refusée.");

                await client.AuthenticateAsync(settings.Username, settings.Password, deadline.Token);
                await client.SendAsync(message, deadline.Token);
                await client.DisconnectAsync(true, deadline.Token);

                _logger.LogInformation("E-mail {MessageId} envoyé à {Recipient}.", message.MessageId, email.To);
                return true;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                _logger.LogError("Envoi SMTP vers {Recipient} abandonné : délai de {Timeout} s dépassé ({Host}:{Port}).",
                    email.To, settings.TimeoutSeconds, settings.Host, settings.Port);
                return false;
            }
            catch (Exception ex)
            {
                // Les exceptions MailKit ne portent ni identifiant ni mot de passe ; aucun
                // journal de protocole n'est activé (il contiendrait l'AUTH encodé).
                _logger.LogError(ex, "Échec de l'envoi SMTP vers {Recipient} ({Host}:{Port}).",
                    email.To, settings.Host, settings.Port);
                return false;
            }
        }

        private bool TryPrepare(
            OutgoingEmail email,
            [NotNullWhen(true)] out EmailSettings? settings,
            [NotNullWhen(true)] out MimeMessage? message)
        {
            settings = null;
            message = null;
            try
            {
                EmailSettings current = _options.Value;
                if (!current.IsConfigured)
                {
                    _logger.LogWarning("SMTP non configuré ({Section}:Host vide) : e-mail « {Subject} » non envoyé.",
                        EmailSettings.SectionName, email.Subject);
                    return false;
                }

                IReadOnlyList<string> errors = current.GetConfigurationErrors();
                if (errors.Count > 0)
                {
                    _logger.LogError("Configuration SMTP invalide, e-mail non envoyé : {Errors}.", string.Join(" ; ", errors));
                    return false;
                }

                message = EmailMessageBuilder.Build(current, email);
                settings = current;
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError("E-mail rejeté avant envoi : {Reason}", ex.Message);
                return false;
            }
        }
    }
}
