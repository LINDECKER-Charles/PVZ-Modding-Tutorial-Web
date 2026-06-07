namespace BoilerplateJWT.Domain.Entities.Payments
{
    public enum DonationType
    {
        Oneshot,
        SubscriptionMonthly,
        SubscriptionYearly
    }

    public enum DonationStatus
    {
        Pending,
        Completed,
        Failed,
        Refunded,
        Cancelled
    }
}
