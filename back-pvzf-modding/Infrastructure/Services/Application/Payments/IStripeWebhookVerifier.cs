using Stripe;

namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    /// <summary>
    /// Authentifie un appel webhook Stripe (signature HMAC de l'en-tête <c>Stripe-Signature</c>,
    /// fenêtre de tolérance sur l'horodatage) et désérialise l'événement.
    /// </summary>
    public interface IStripeWebhookVerifier
    {
        /// <exception cref="UnauthorizedAccessException">Signature absente, invalide ou expirée.</exception>
        /// <exception cref="PaymentsUnavailableException">Secret webhook non configuré.</exception>
        Event Verify(string payload, string signatureHeader);
    }
}
