using BoilerplateJWT.Domain.Entities.Payments;

namespace BoilerplateJWT.API_Layer.Dtos.Payments
{
    public record CreateCheckoutRequest(int AmountCents, DonationType Type, string? Email);
    public record CreateCheckoutResponse(string Url);
    public record SupporterStatusResponse(bool IsSupporter, DateTime? Since, int? DurationDays);

    public record DonationSummary(
        int Id,
        int AmountCents,
        string Currency,
        DonationType Type,
        DonationStatus Status,
        DateTime CreatedAt,
        DateTime? CompletedAt,
        bool HasActiveSubscription
    );

    public record PortalSessionResponse(string Url);
}
