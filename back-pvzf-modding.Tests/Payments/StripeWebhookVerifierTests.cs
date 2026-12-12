using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using BoilerplateJWT.Tests.Admin.Backups;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Stripe;
using Xunit;
using static BoilerplateJWT.Tests.Payments.StripeWebhookFixtures;

namespace BoilerplateJWT.Tests.Payments
{
    /// <summary>
    /// <see cref="StripeWebhookVerifier"/> : signature HMAC, fenêtre anti-rejeu et secret absent,
    /// éprouvés avec de vrais en-têtes <c>Stripe-Signature</c> (aucun appel réseau).
    /// </summary>
    public sealed class StripeWebhookVerifierTests
    {
        private static readonly string Payload =
            Event("evt_verify_1", EventTypes.CheckoutSessionCompleted, CheckoutSession("cs_test_verify"));

        private static StripeWebhookVerifier Make(string? secret = Secret, DateTimeOffset? now = null)
        {
            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Stripe:WebhookSecret"] = secret })
                .Build();
            return new StripeWebhookVerifier(
                config, new ManualTimeProvider(now ?? Now), NullLogger<StripeWebhookVerifier>.Instance);
        }

        [Fact]
        public void ValidSignature_ReturnsTypedEvent()
        {
            Event stripeEvent = Make().Verify(Payload, Sign(Payload));

            Assert.Equal("evt_verify_1", stripeEvent.Id);
            Assert.Equal(EventTypes.CheckoutSessionCompleted, stripeEvent.Type);
            Assert.Equal("cs_test_verify", Assert.IsType<Stripe.Checkout.Session>(stripeEvent.Data.Object).Id);
        }

        [Fact]
        public void TamperedPayload_Rejected()
        {
            string header = Sign(Payload);
            string tampered = Payload.Replace("cs_test_verify", "cs_test_other", StringComparison.Ordinal);

            Assert.Throws<UnauthorizedAccessException>(() => Make().Verify(tampered, header));
        }

        [Fact]
        public void SignedWithAnotherSecret_Rejected()
        {
            Assert.Throws<UnauthorizedAccessException>(
                () => Make().Verify(Payload, Sign(Payload, secret: "whsec_someone_else")));
        }

        [Theory]
        [InlineData("")]
        [InlineData("sig")]
        [InlineData("t=1765540800")]
        [InlineData("v1=deadbeef")]
        public void MalformedHeader_Rejected(string header)
        {
            Assert.Throws<UnauthorizedAccessException>(() => Make().Verify(Payload, header));
        }

        [Theory]
        [InlineData(StripeWebhookVerifier.ToleranceSeconds - 1, true)]
        [InlineData(StripeWebhookVerifier.ToleranceSeconds + 1, false)]
        public void TimestampTolerance_ReplayWindow(long ageSeconds, bool accepted)
        {
            StripeWebhookVerifier verifier = Make(now: Now.AddSeconds(ageSeconds));
            string header = Sign(Payload, at: Now);

            if (accepted)
                Assert.Equal("evt_verify_1", verifier.Verify(Payload, header).Id);
            else
                Assert.Throws<UnauthorizedAccessException>(() => verifier.Verify(Payload, header));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void MissingSecret_PaymentsUnavailable_EvenForPayloadSignedWithEmptyKey(string? secret)
        {
            // Un secret vide accepterait toute signature HMAC calculée avec une clé vide.
            string forged = Sign(Payload, secret: string.Empty);

            PaymentsUnavailableException ex = Assert.Throws<PaymentsUnavailableException>(
                () => Make(secret).Verify(Payload, forged));
            Assert.Equal("Stripe:WebhookSecret", ex.MissingSetting);
        }
    }
}
