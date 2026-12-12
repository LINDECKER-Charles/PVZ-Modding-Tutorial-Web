using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Tests.Admin.Backups;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Stripe;
using Stripe.Checkout;
using Xunit;
using static BoilerplateJWT.Tests.Payments.StripeWebhookFixtures;

namespace BoilerplateJWT.Tests.Payments
{
    /// <summary>
    /// <see cref="StripeService"/> sans réseau : les deux appels SDK sont remplacés par leurs seams
    /// (options capturées), et les webhooks passent par la vraie vérification de signature avec des
    /// événements signés (<see cref="StripeWebhookFixtures"/>).
    /// </summary>
    public sealed class StripeServiceTests : IDisposable
    {
        private const string BaseUrl = "https://app.test";

        private readonly AppDbContext _db;
        private readonly RecordingAuditLogger _audit = new();
        private readonly TestableStripeService _service;

        public StripeServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"stripe-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _service = MakeService(Settings());
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private static Dictionary<string, string?> Settings() => new()
        {
            ["App:BaseUrl"] = BaseUrl + "/",
            ["Stripe:SecretKey"] = "sk_test_dummy",
            ["Stripe:WebhookSecret"] = Secret,
            ["Stripe:MinAmountCents"] = "100",
            ["Stripe:MaxAmountCents"] = "50000",
        };

        private TestableStripeService MakeService(Dictionary<string, string?> settings)
        {
            IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            StripeWebhookVerifier verifier = new(
                config, new ManualTimeProvider(Now), NullLogger<StripeWebhookVerifier>.Instance);
            return new TestableStripeService(_db, config, verifier, _audit);
        }

        private User SeedUser(int id, string email, string? stripeCustomerId = null, string language = "en")
        {
            User u = new()
            {
                Id = id, Email = email, Slug = $"u{id}", Username = $"u{id}", Password = "x", Role = Roles.User,
                StripeCustomerId = stripeCustomerId, PreferredLanguage = language
            };
            _db.Users.Add(u);
            _db.SaveChanges();
            return u;
        }

        private Donation SeedDonation(
            string sessionId, int? userId = null, string email = "donor@b.com",
            DonationStatus status = DonationStatus.Pending, string? paymentIntentId = null, string? subscriptionId = null)
        {
            Donation d = new()
            {
                UserId = userId, Email = email, AmountCents = 500, Type = DonationType.Oneshot,
                StripeSessionId = sessionId, Status = status,
                StripePaymentIntentId = paymentIntentId, StripeSubscriptionId = subscriptionId
            };
            _db.Donations.Add(d);
            _db.SaveChanges();
            return d;
        }

        private Task Deliver(string eventId, string type, object dataObject)
        {
            string payload = Event(eventId, type, dataObject);
            return _service.HandleWebhookAsync(payload, Sign(payload));
        }

        private Donation Reload(int id)
        {
            _db.ChangeTracker.Clear();
            return _db.Donations.Include(d => d.User).Single(d => d.Id == id);
        }

        // ------------------------------------------------------------------ Checkout

        [Theory]
        [InlineData(50)]      // < min
        [InlineData(50001)]   // > max
        public async Task CreateCheckout_AmountOutOfRange_Throws(int amount)
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.CreateCheckoutSessionAsync(amount, DonationType.Oneshot, null, "a@b.com", "fr"));
        }

        [Fact]
        public async Task CreateCheckout_Anonymous_InvalidEmail_Throws()
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.CreateCheckoutSessionAsync(500, DonationType.Oneshot, null, "not-an-email", "fr"));
        }

        [Fact]
        public async Task CreateCheckout_Anonymous_EmailBelongsToExistingUser_Throws()
        {
            SeedUser(1, "taken@b.com");
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.CreateCheckoutSessionAsync(500, DonationType.Oneshot, null, "taken@b.com", "fr"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("   ")]
        public async Task CreateCheckout_Anonymous_WithoutEmail_LetsStripeCollectIt(string? email)
        {
            CheckoutSessionResult result = await _service.CreateCheckoutSessionAsync(500, DonationType.Oneshot, null, email, "fr");

            Assert.Null(_service.LastSession!.CustomerEmail);
            Assert.Null(_service.LastSession.Customer);
            Donation donation = _db.Donations.Single(d => d.StripeSessionId == result.SessionId);
            Assert.Equal(string.Empty, donation.Email);
            Assert.Equal(DonationStatus.Pending, donation.Status);
        }

        [Theory]
        [InlineData("ja", "ja")]
        [InlineData("ZH-hans", "zh-Hans")]
        [InlineData("xx", "en")]   // langue inconnue, anonyme : langue par défaut
        [InlineData(null, "en")]
        public async Task CreateCheckout_ReturnUrls_FollowDonorLanguage(string? language, string expected)
        {
            await _service.CreateCheckoutSessionAsync(500, DonationType.Oneshot, null, "anon@b.com", language);

            SessionCreateOptions options = _service.LastSession!;
            Assert.Equal($"{BaseUrl}/{expected}/donation/success?session_id={{CHECKOUT_SESSION_ID}}", options.SuccessUrl);
            Assert.Equal($"{BaseUrl}/{expected}/donation/cancel", options.CancelUrl);
            Assert.Equal("anon@b.com", options.CustomerEmail);
            Assert.Equal("payment", options.Mode);
            Assert.Equal("eur", options.LineItems.Single().PriceData.Currency);
        }

        [Fact]
        public async Task CreateCheckout_Authenticated_UnknownLanguage_FallsBackToAccountLanguage_AndIgnoresClientEmail()
        {
            SeedUser(1, "member@b.com", language: "ko");

            await _service.CreateCheckoutSessionAsync(1200, DonationType.SubscriptionYearly, 1, "attacker@evil.com", "??");

            SessionCreateOptions options = _service.LastSession!;
            Assert.StartsWith($"{BaseUrl}/ko/donation/success", options.SuccessUrl);
            Assert.Equal("member@b.com", options.CustomerEmail);
            Assert.Equal("subscription", options.Mode);
            Assert.Equal("year", options.LineItems.Single().PriceData.Recurring.Interval);
            Assert.Equal("1", options.Metadata["userId"]);
            Assert.Equal("member@b.com", _db.Donations.Single().Email);
            Assert.Contains(_audit.Entries, e => e.Action == "DONATION_SESSION_CREATED" && e.Message.Contains("12.00 €"));
        }

        [Fact]
        public async Task CreateCheckout_ReturningDonor_ReusesStripeCustomer()
        {
            SeedUser(1, "member@b.com", stripeCustomerId: "cus_existing");

            await _service.CreateCheckoutSessionAsync(500, DonationType.SubscriptionMonthly, 1, null, "fr");

            Assert.Equal("cus_existing", _service.LastSession!.Customer);
            Assert.Null(_service.LastSession.CustomerEmail);
        }

        [Theory]
        [InlineData("Stripe:SecretKey", null)]
        [InlineData("Stripe:SecretKey", "")]
        [InlineData("App:BaseUrl", " ")]
        public async Task CreateCheckout_MissingSetting_PaymentsUnavailable_BeforeAnyWrite(string key, string? value)
        {
            Dictionary<string, string?> settings = Settings();
            settings[key] = value;
            TestableStripeService service = MakeService(settings);

            PaymentsUnavailableException ex = await Assert.ThrowsAsync<PaymentsUnavailableException>(
                () => service.CreateCheckoutSessionAsync(500, DonationType.Oneshot, null, "a@b.com", "fr"));

            Assert.Equal(key, ex.MissingSetting);
            Assert.Null(service.LastSession);
            Assert.Empty(_db.Donations);
        }

        // ------------------------------------------------------------------ Portail

        [Fact]
        public async Task BillingPortal_UnknownUser_Throws()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateBillingPortalSessionAsync(999, "fr"));
        }

        [Fact]
        public async Task BillingPortal_NoStripeCustomerId_Throws()
        {
            SeedUser(1, "u@b.com", stripeCustomerId: null);
            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateBillingPortalSessionAsync(1, "fr"));
        }

        [Fact]
        public async Task BillingPortal_ReturnsToLocalizedHistory()
        {
            SeedUser(1, "u@b.com", stripeCustomerId: "cus_1", language: "vi");

            string url = await _service.CreateBillingPortalSessionAsync(1, "es");
            Assert.Equal("https://portal.stripe.test/session", url);
            Assert.Equal("cus_1", _service.LastPortal!.Customer);
            Assert.Equal($"{BaseUrl}/es/donation/history", _service.LastPortal.ReturnUrl);

            await _service.CreateBillingPortalSessionAsync(1, null);
            Assert.Equal($"{BaseUrl}/vi/donation/history", _service.LastPortal.ReturnUrl);
        }

        // ------------------------------------------------------------------ Webhooks

        [Fact]
        public async Task Webhook_InvalidSignature_Unauthorized_NothingRecorded()
        {
            Donation seeded = SeedDonation("cs_1");
            string payload = Event("evt_1", EventTypes.CheckoutSessionCompleted, CheckoutSession("cs_1"));

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => _service.HandleWebhookAsync(payload, Sign(payload, secret: "whsec_forged")));

            Assert.Empty(_db.ProcessedStripeEvents);
            Assert.Equal(DonationStatus.Pending, Reload(seeded.Id).Status);
        }

        [Fact]
        public async Task Webhook_CheckoutCompleted_Paid_CompletesDonation_GrantsBadge_LinksCustomer()
        {
            SeedUser(1, "member@b.com");
            Donation seeded = SeedDonation("cs_1", userId: 1, email: "member@b.com");

            await Deliver("evt_1", EventTypes.CheckoutSessionCompleted, CheckoutSession(
                "cs_1", customerId: "cus_new", paymentIntentId: "pi_1",
                customerEmail: "member@b.com", detailsEmail: "MEMBER@b.com"));

            Donation donation = Reload(seeded.Id);
            Assert.Equal(DonationStatus.Completed, donation.Status);
            Assert.NotNull(donation.CompletedAt);
            Assert.Equal("pi_1", donation.StripePaymentIntentId);
            Assert.Equal("cus_new", donation.StripeCustomerId);
            Assert.NotNull(donation.User!.SupporterSince);
            Assert.Equal("cus_new", donation.User.StripeCustomerId);
            Assert.Equal(EventTypes.CheckoutSessionCompleted, _db.ProcessedStripeEvents.Single().EventType);
            Assert.Single(_audit.Entries, e => e.Action == "DONATION_COMPLETED" && e.UserId == 1 && e.Message.Contains("5.00 €"));
        }

        [Fact]
        public async Task Webhook_CheckoutCompleted_ReusedCustomer_NoCustomerEmail_StillGrantsBadge()
        {
            // Session créée avec `customer` : Stripe ne renseigne pas customer_email.
            SeedUser(1, "member@b.com", stripeCustomerId: "cus_existing");
            Donation seeded = SeedDonation("cs_1", userId: 1, email: "member@b.com");

            await Deliver("evt_1", EventTypes.CheckoutSessionCompleted, CheckoutSession(
                "cs_1", customerId: "cus_existing", subscriptionId: "sub_1", paymentIntentId: null,
                customerEmail: null, detailsEmail: "member@b.com"));

            Donation donation = Reload(seeded.Id);
            Assert.Equal(DonationStatus.Completed, donation.Status);
            Assert.Equal("sub_1", donation.StripeSubscriptionId);
            Assert.NotNull(donation.User!.SupporterSince);
            Assert.Equal("cus_existing", donation.User.StripeCustomerId);
        }

        [Fact]
        public async Task Webhook_CheckoutCompleted_EmailMismatch_BadgeGranted_CustomerNotLinked()
        {
            SeedUser(1, "member@b.com");
            Donation seeded = SeedDonation("cs_1", userId: 1, email: "member@b.com");

            await Deliver("evt_1", EventTypes.CheckoutSessionCompleted, CheckoutSession(
                "cs_1", customerId: "cus_other", detailsEmail: "someone@else.com"));

            Donation donation = Reload(seeded.Id);
            Assert.Equal(DonationStatus.Completed, donation.Status);
            Assert.NotNull(donation.User!.SupporterSince);
            Assert.Null(donation.User.StripeCustomerId);
        }

        [Fact]
        public async Task Webhook_AnonymousWithoutEmail_EmailCapturedFromStripe()
        {
            Donation seeded = SeedDonation("cs_1", email: string.Empty);

            await Deliver("evt_1", EventTypes.CheckoutSessionCompleted, CheckoutSession("cs_1", detailsEmail: "anon@b.com"));

            Donation donation = Reload(seeded.Id);
            Assert.Equal(DonationStatus.Completed, donation.Status);
            Assert.Equal("anon@b.com", donation.Email);
        }

        [Fact]
        public async Task Webhook_DelayedPayment_StaysPending_ThenAsyncSuccessCompletes()
        {
            SeedUser(1, "member@b.com");
            Donation seeded = SeedDonation("cs_1", userId: 1, email: "member@b.com");

            await Deliver("evt_1", EventTypes.CheckoutSessionCompleted, CheckoutSession("cs_1", paymentStatus: "unpaid"));

            Donation pending = Reload(seeded.Id);
            Assert.Equal(DonationStatus.Pending, pending.Status);
            Assert.Equal("pi_test_1", pending.StripePaymentIntentId);
            Assert.Null(pending.User!.SupporterSince);
            Assert.DoesNotContain(_audit.Entries, e => e.Action == "DONATION_COMPLETED");

            await Deliver("evt_2", EventTypes.CheckoutSessionAsyncPaymentSucceeded, CheckoutSession("cs_1"));

            Donation completed = Reload(seeded.Id);
            Assert.Equal(DonationStatus.Completed, completed.Status);
            Assert.NotNull(completed.User!.SupporterSince);
            Assert.Single(_audit.Entries, e => e.Action == "DONATION_COMPLETED");
        }

        [Fact]
        public async Task Webhook_AsyncPaymentFailed_MarksFailed()
        {
            Donation seeded = SeedDonation("cs_1");

            await Deliver("evt_1", EventTypes.CheckoutSessionAsyncPaymentFailed, CheckoutSession("cs_1", paymentStatus: "unpaid"));

            Assert.Equal(DonationStatus.Failed, Reload(seeded.Id).Status);
            Assert.Single(_audit.Entries, e => e.Action == "DONATION_FAILED");
        }

        [Fact]
        public async Task Webhook_CheckoutExpired_CancelsOnlyPendingDonations()
        {
            Donation abandoned = SeedDonation("cs_1");
            Donation paid = SeedDonation("cs_2", status: DonationStatus.Completed);

            await Deliver("evt_1", EventTypes.CheckoutSessionExpired, CheckoutSession("cs_1", paymentStatus: "unpaid"));
            await Deliver("evt_2", EventTypes.CheckoutSessionExpired, CheckoutSession("cs_2", paymentStatus: "unpaid"));

            Assert.Equal(DonationStatus.Cancelled, Reload(abandoned.Id).Status);
            Assert.Equal(DonationStatus.Completed, Reload(paid.Id).Status);
        }

        [Fact]
        public async Task Webhook_SameEventTwice_AppliedOnce()
        {
            Donation seeded = SeedDonation("cs_1");
            string payload = Event("evt_dup", EventTypes.CheckoutSessionCompleted, CheckoutSession("cs_1"));

            await _service.HandleWebhookAsync(payload, Sign(payload));
            await _service.HandleWebhookAsync(payload, Sign(payload));

            Assert.Equal(DonationStatus.Completed, Reload(seeded.Id).Status);
            Assert.Single(_db.ProcessedStripeEvents);
            Assert.Single(_audit.Entries, e => e.Action == "DONATION_COMPLETED");
        }

        [Fact]
        public async Task Webhook_UnknownSession_RecordedWithoutEffect()
        {
            await Deliver("evt_1", EventTypes.CheckoutSessionCompleted, CheckoutSession("cs_from_another_app"));

            Assert.Single(_db.ProcessedStripeEvents);
            Assert.Empty(_audit.Entries);
        }

        [Fact]
        public async Task Webhook_UnhandledType_RecordedWithoutEffect()
        {
            Donation seeded = SeedDonation("cs_1");

            await Deliver("evt_1", "invoice.paid", new Dictionary<string, object?> { ["id"] = "in_1", ["object"] = "invoice" });

            Assert.Equal("invoice.paid", _db.ProcessedStripeEvents.Single().EventType);
            Assert.Equal(DonationStatus.Pending, Reload(seeded.Id).Status);
        }

        [Fact]
        public async Task Webhook_FullRefund_MarksRefunded()
        {
            Donation seeded = SeedDonation("cs_1", status: DonationStatus.Completed, paymentIntentId: "pi_1");

            await Deliver("evt_1", EventTypes.ChargeRefunded, Charge("pi_1", refunded: true));

            Assert.Equal(DonationStatus.Refunded, Reload(seeded.Id).Status);
            Assert.Single(_audit.Entries, e => e.Action == "DONATION_REFUNDED");
        }

        [Fact]
        public async Task Webhook_PartialRefund_KeepsStatus_Audited()
        {
            Donation seeded = SeedDonation("cs_1", status: DonationStatus.Completed, paymentIntentId: "pi_1");

            await Deliver("evt_1", EventTypes.ChargeRefunded, Charge("pi_1", refunded: false, amountRefunded: 200));

            Assert.Equal(DonationStatus.Completed, Reload(seeded.Id).Status);
            Assert.Single(_audit.Entries, e => e.Action == "DONATION_PARTIALLY_REFUNDED" && e.Message.Contains("2.00 €"));
        }

        [Fact]
        public async Task Webhook_RefundWithoutPaymentIntent_DoesNotTouchDonationsWithoutPaymentIntent()
        {
            // Sans garde, « StripePaymentIntentId == null » viserait ce don sans rapport.
            Donation unrelated = SeedDonation("cs_1", status: DonationStatus.Completed, paymentIntentId: null);

            await Deliver("evt_1", EventTypes.ChargeRefunded, Charge(paymentIntentId: null, refunded: true));

            Assert.Equal(DonationStatus.Completed, Reload(unrelated.Id).Status);
            Assert.Empty(_audit.Entries);
        }

        [Fact]
        public async Task Webhook_DisputeCreated_AuditedOnly()
        {
            Donation seeded = SeedDonation("cs_1", status: DonationStatus.Completed, paymentIntentId: "pi_1");

            await Deliver("evt_1", EventTypes.ChargeDisputeCreated, Dispute("pi_1"));

            Assert.Equal(DonationStatus.Completed, Reload(seeded.Id).Status);
            Assert.Single(_audit.Entries, e => e.Action == "DONATION_DISPUTED" && e.Message.Contains("fraudulent"));
        }

        [Fact]
        public async Task Webhook_SubscriptionDeleted_CancelsLatestDonationOfSubscription()
        {
            Donation seeded = SeedDonation("cs_1", status: DonationStatus.Completed, subscriptionId: "sub_1");

            await Deliver("evt_1", EventTypes.CustomerSubscriptionDeleted, Subscription("sub_1"));

            Assert.Equal(DonationStatus.Cancelled, Reload(seeded.Id).Status);
            Assert.Single(_audit.Entries, e => e.Action == "DONATION_SUBSCRIPTION_CANCELLED");
        }

        [Fact]
        public async Task Webhook_SecretNotConfigured_PaymentsUnavailable()
        {
            Dictionary<string, string?> settings = Settings();
            settings["Stripe:WebhookSecret"] = "";
            TestableStripeService service = MakeService(settings);
            string payload = Event("evt_1", EventTypes.CheckoutSessionCompleted, CheckoutSession("cs_1"));

            await Assert.ThrowsAsync<PaymentsUnavailableException>(
                () => service.HandleWebhookAsync(payload, Sign(payload, secret: string.Empty)));
        }

        // ------------------------------------------------------------------ Doublures

        private sealed class TestableStripeService : StripeService
        {
            public TestableStripeService(AppDbContext db, IConfiguration config, IStripeWebhookVerifier verifier, IAuditLogger audit)
                : base(db, config, verifier, audit, NullLogger<StripeService>.Instance)
            {
            }

            public SessionCreateOptions? LastSession { get; private set; }
            public Stripe.BillingPortal.SessionCreateOptions? LastPortal { get; private set; }

            protected override Task<Session> CreateSessionAsync(SessionCreateOptions options, CancellationToken ct)
            {
                LastSession = options;
                string id = $"cs_test_{Guid.NewGuid():N}";
                return Task.FromResult(new Session { Id = id, Url = $"https://checkout.stripe.test/{id}" });
            }

            protected override Task<Stripe.BillingPortal.Session> CreatePortalSessionAsync(
                Stripe.BillingPortal.SessionCreateOptions options, CancellationToken ct)
            {
                LastPortal = options;
                return Task.FromResult(new Stripe.BillingPortal.Session { Url = "https://portal.stripe.test/session" });
            }
        }

        private sealed class RecordingAuditLogger : IAuditLogger
        {
            public List<(string Action, int? UserId, string Message)> Entries { get; } = new();

            public Task LogAsync(string action, int? userId, string message)
            {
                Entries.Add((action, userId, message));
                return Task.CompletedTask;
            }

            public Task LogAsync(AuditLogEntry entry) => Task.CompletedTask;
        }
    }
}
