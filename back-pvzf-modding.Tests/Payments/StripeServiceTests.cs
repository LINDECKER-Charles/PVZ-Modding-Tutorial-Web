using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BoilerplateJWT.Tests.Payments
{
    /// <summary>
    /// Tests d'<see cref="StripeService"/> limités aux branches isolables SANS appel réseau Stripe :
    /// validation du montant (min/max), validation/anti-usurpation de l'email anonyme, et garde-fous
    /// du portail de facturation (utilisateur introuvable, absence de StripeCustomerId).
    /// <para>
    /// La création effective de session (SessionService.CreateAsync), le portail facturation et le
    /// traitement webhook (EventUtility.ConstructEvent) requièrent le SDK/réseau Stripe ou une
    /// signature valide : non couverts ici (nécessiteraient un mock du SDK Stripe). On exerce
    /// uniquement la logique métier antérieure à ces appels.
    /// </para>
    /// </summary>
    public sealed class StripeServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly StripeService _service;

        public StripeServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"stripe-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);

            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Stripe:SecretKey"] = "sk_test_dummy",
                    ["Stripe:MinAmountCents"] = "100",
                    ["Stripe:MaxAmountCents"] = "50000",
                    ["Stripe:SuccessUrl"] = "https://app.test/success",
                    ["Stripe:CancelUrl"] = "https://app.test/cancel"
                })
                .Build();

            _service = new StripeService(_db, config, new NoOpAuditLogger(), NullLogger<StripeService>.Instance);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private User SeedUser(int id, string email, string? stripeCustomerId = null)
        {
            User u = new() { Id = id, Email = email, Slug = $"u{id}", Username = $"u{id}", Password = "x", Role = Roles.User, StripeCustomerId = stripeCustomerId };
            _db.Users.Add(u);
            _db.SaveChanges();
            return u;
        }

        [Theory]
        [InlineData(50)]      // < min
        [InlineData(50001)]   // > max
        public async Task CreateCheckout_AmountOutOfRange_Throws(int amount)
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.CreateCheckoutSessionAsync(amount, DonationType.Oneshot, userId: null, email: "a@b.com"));
        }

        [Fact]
        public async Task CreateCheckout_Anonymous_InvalidEmail_Throws()
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.CreateCheckoutSessionAsync(500, DonationType.Oneshot, userId: null, email: "not-an-email"));
        }

        [Fact]
        public async Task CreateCheckout_Anonymous_NullEmail_Throws()
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.CreateCheckoutSessionAsync(500, DonationType.Oneshot, userId: null, email: null));
        }

        [Fact]
        public async Task CreateCheckout_Anonymous_EmailBelongsToExistingUser_Throws()
        {
            SeedUser(1, "taken@b.com");
            // Un anonyme ne peut pas utiliser l'email d'un compte existant.
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.CreateCheckoutSessionAsync(500, DonationType.Oneshot, userId: null, email: "taken@b.com"));
        }

        [Fact]
        public async Task BillingPortal_UnknownUser_Throws()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _service.CreateBillingPortalSessionAsync(999));
        }

        [Fact]
        public async Task BillingPortal_NoStripeCustomerId_Throws()
        {
            SeedUser(1, "u@b.com", stripeCustomerId: null);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _service.CreateBillingPortalSessionAsync(1));
        }

        private sealed class NoOpAuditLogger : IAuditLogger
        {
            public Task LogAsync(string action, int? userId, string message) => Task.CompletedTask;
            public Task LogAsync(AuditLogEntry entry) => Task.CompletedTask;
        }
    }
}
