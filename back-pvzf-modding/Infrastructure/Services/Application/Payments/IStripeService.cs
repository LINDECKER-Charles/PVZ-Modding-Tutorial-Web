using BoilerplateJWT.Domain.Entities.Payments;

namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    public record CheckoutSessionResult(string Url, string SessionId);

    public interface IStripeService
    {
        Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
            int amountCents,
            DonationType type,
            int? userId,
            string? email,
            CancellationToken ct = default);

        Task HandleWebhookAsync(string payload, string signatureHeader, CancellationToken ct = default);

        Task<string> CreateBillingPortalSessionAsync(int userId, CancellationToken ct = default);
    }
}
