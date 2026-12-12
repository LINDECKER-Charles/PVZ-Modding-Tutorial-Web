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
            string? language,
            CancellationToken ct = default);

        Task HandleWebhookAsync(string payload, string signatureHeader, CancellationToken ct = default);

        Task<string> CreateBillingPortalSessionAsync(int userId, string? language, CancellationToken ct = default);
    }
}
