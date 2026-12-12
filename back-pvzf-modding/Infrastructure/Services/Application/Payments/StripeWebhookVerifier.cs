using Stripe;

namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    /// <inheritdoc cref="IStripeWebhookVerifier"/>
    public sealed class StripeWebhookVerifier : IStripeWebhookVerifier
    {
        /// <summary>Fenêtre anti-rejeu recommandée par Stripe (5 min).</summary>
        public const long ToleranceSeconds = 300;

        private readonly IConfiguration _config;
        private readonly TimeProvider _time;
        private readonly ILogger<StripeWebhookVerifier> _logger;

        public StripeWebhookVerifier(IConfiguration config, TimeProvider time, ILogger<StripeWebhookVerifier> logger)
        {
            _config = config;
            _time = time;
            _logger = logger;
        }

        public Event Verify(string payload, string signatureHeader)
        {
            // Un secret vide donnerait une clé HMAC vide : n'importe qui pourrait signer.
            string? secret = _config["Stripe:WebhookSecret"];
            if (string.IsNullOrWhiteSpace(secret))
                throw new PaymentsUnavailableException("Stripe:WebhookSecret");

            try
            {
                // throwOnApiVersionMismatch: false — la version d'API de l'endpoint peut différer
                // de celle compilée dans Stripe.net ; les champs lus sont stables entre versions.
                return EventUtility.ConstructEvent(
                    payload,
                    signatureHeader,
                    secret,
                    ToleranceSeconds,
                    _time.GetUtcNow().ToUnixTimeSeconds(),
                    throwOnApiVersionMismatch: false);
            }
            catch (StripeException ex)
            {
                _logger.LogWarning("Webhook Stripe rejeté : {Reason}", ex.Message);
                throw new UnauthorizedAccessException("Signature webhook invalide.");
            }
        }
    }
}
