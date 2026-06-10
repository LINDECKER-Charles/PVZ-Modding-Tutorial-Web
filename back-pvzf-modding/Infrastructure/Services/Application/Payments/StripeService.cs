using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;
using Stripe;
using Stripe.Checkout;

namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    public class StripeService : IStripeService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IAuditLogger _auditLogger;
        private readonly ILogger<StripeService> _logger;

        public StripeService(
            AppDbContext context,
            IConfiguration config,
            IAuditLogger auditLogger,
            ILogger<StripeService> logger)
        {
            _context = context;
            _config = config;
            _auditLogger = auditLogger;
            _logger = logger;

            StripeConfiguration.ApiKey = _config["Stripe:SecretKey"]
                ?? throw new InvalidOperationException("Stripe:SecretKey manquant");
        }

        public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
            int amountCents,
            DonationType type,
            int? userId,
            string? email,
            CancellationToken ct = default)
        {
            int min = _config.GetValue<int?>("Stripe:MinAmountCents") ?? 100;
            int max = _config.GetValue<int?>("Stripe:MaxAmountCents") ?? 50000;

            if (amountCents < min || amountCents > max)
                throw new ArgumentException($"Montant hors limite ({min / 100}€ – {max / 100}€).");

            User? user = userId.HasValue
                ? await _context.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct)
                : null;

            // Si authentifié, on IGNORE le email fourni par le client : un attaquant ne peut
            // pas injecter l'email d'un autre utilisateur. Si anonyme, on valide le format
            // et on s'assure que l'email ne correspond à AUCUN compte existant (sinon un
            // attaquant pourrait polluer l'inbox Stripe d'un user ciblé ou rattacher un
            // StripeCustomerId via le webhook).
            string effectiveEmail;
            if (user != null)
            {
                effectiveEmail = user.Email;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
                    throw new ArgumentException("Email invalide.");

                bool emailBelongsToExistingUser = await _context.Users
                    .AsNoTracking()
                    .AnyAsync(u => u.Email == email, ct);
                if (emailBelongsToExistingUser)
                    throw new ArgumentException("Connectez-vous pour utiliser cette adresse.");

                effectiveEmail = email;
            }

            bool isSubscription = type != DonationType.Oneshot;
            string productName = type switch
            {
                DonationType.SubscriptionMonthly => "Soutien mensuel",
                DonationType.SubscriptionYearly => "Soutien annuel",
                _ => "Don unique"
            };

            SessionCreateOptions options = new()
            {
                Mode = isSubscription ? "subscription" : "payment",
                SuccessUrl = _config["Stripe:SuccessUrl"]
                    ?? throw new InvalidOperationException("Stripe:SuccessUrl manquant"),
                CancelUrl = _config["Stripe:CancelUrl"]
                    ?? throw new InvalidOperationException("Stripe:CancelUrl manquant"),
                LineItems = new List<SessionLineItemOptions>
                {
                    new()
                    {
                        Quantity = 1,
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = "eur",
                            UnitAmount = amountCents,
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = productName
                            },
                            Recurring = isSubscription
                                ? new SessionLineItemPriceDataRecurringOptions
                                {
                                    Interval = type == DonationType.SubscriptionMonthly ? "month" : "year"
                                }
                                : null
                        }
                    }
                },
                Metadata = new Dictionary<string, string>
                {
                    { "userId", userId?.ToString() ?? string.Empty },
                    { "type", type.ToString() }
                }
            };

            // Réutilisation du Customer Stripe existant si disponible (seulement pour users connectés)
            if (!string.IsNullOrEmpty(user?.StripeCustomerId))
                options.Customer = user.StripeCustomerId;
            else if (!string.IsNullOrEmpty(effectiveEmail))
                options.CustomerEmail = effectiveEmail;

            Session session = await CreateSessionAsync(options, ct);

            Donation donation = new()
            {
                UserId = userId,
                Email = effectiveEmail,
                AmountCents = amountCents,
                Currency = "EUR",
                Type = type,
                StripeSessionId = session.Id,
                Status = DonationStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.Donations.Add(donation);
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync(
                "DONATION_SESSION_CREATED",
                userId ?? 0,
                $"Session {session.Id} créée pour {amountCents / 100}€ ({type})");

            return new CheckoutSessionResult(session.Url, session.Id);
        }

        public async Task HandleWebhookAsync(string payload, string signatureHeader, CancellationToken ct = default)
        {
            string webhookSecret = _config["Stripe:WebhookSecret"]
                ?? throw new InvalidOperationException("Stripe:WebhookSecret manquant");

            Event stripeEvent;
            try
            {
                // throwOnApiVersionMismatch: false — on accepte les events produits par
                // le compte Stripe même si la version API par défaut du compte diffère
                // de celle compilée dans Stripe.net. Les champs qu'on lit (Id, CustomerId,
                // SubscriptionId, PaymentIntentId) sont stables entre versions.
                stripeEvent = EventUtility.ConstructEvent(
                    payload,
                    signatureHeader,
                    webhookSecret,
                    throwOnApiVersionMismatch: false);
            }
            catch (StripeException ex)
            {
                _logger.LogWarning(ex, "Signature webhook Stripe invalide");
                throw new UnauthorizedAccessException("Signature webhook invalide.");
            }

            bool alreadyProcessed = await _context.ProcessedStripeEvents
                .AnyAsync(e => e.EventId == stripeEvent.Id, ct);
            if (alreadyProcessed)
            {
                _logger.LogInformation("Event {EventId} déjà traité, ignoré.", stripeEvent.Id);
                return;
            }

            switch (stripeEvent.Type)
            {
                case "checkout.session.completed":
                    await HandleCheckoutCompletedAsync(stripeEvent, ct);
                    break;

                case "customer.subscription.deleted":
                    await HandleSubscriptionDeletedAsync(stripeEvent, ct);
                    break;

                case "charge.refunded":
                    await HandleChargeRefundedAsync(stripeEvent, ct);
                    break;

                default:
                    _logger.LogDebug("Event non géré : {Type}", stripeEvent.Type);
                    break;
            }

            _context.ProcessedStripeEvents.Add(new ProcessedStripeEvent
            {
                EventId = stripeEvent.Id,
                EventType = stripeEvent.Type,
                ProcessedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync(ct);
        }

        private async Task HandleCheckoutCompletedAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Session session)
                return;

            Donation? donation = await _context.Donations
                .Include(d => d.User)
                .FirstOrDefaultAsync(d => d.StripeSessionId == session.Id, ct);

            if (donation == null)
            {
                _logger.LogWarning("Session {SessionId} introuvable en DB", session.Id);
                return;
            }

            donation.Status = DonationStatus.Completed;
            donation.CompletedAt = DateTime.UtcNow;
            donation.StripeCustomerId = session.CustomerId;
            donation.StripePaymentIntentId = session.PaymentIntentId;
            donation.StripeSubscriptionId = session.SubscriptionId;

            if (donation.User != null)
            {
                // Ne lie StripeCustomerId que si l'email Stripe == email du user
                // (évite qu'un anonyme ayant soumis une donation avec ce StripeSessionId
                // finisse par rattacher son Customer à un compte user non concerné).
                bool emailMatches = !string.IsNullOrEmpty(session.CustomerEmail)
                    && string.Equals(session.CustomerEmail, donation.User.Email, StringComparison.OrdinalIgnoreCase);

                if (emailMatches)
                {
                    donation.User.SupporterSince ??= DateTime.UtcNow;
                    if (string.IsNullOrEmpty(donation.User.StripeCustomerId) && !string.IsNullOrEmpty(session.CustomerId))
                        donation.User.StripeCustomerId = session.CustomerId;
                }
                else
                {
                    _logger.LogWarning(
                        "Donation {DonationId} : email Stripe ({StripeEmail}) ≠ email user ({UserEmail}), StripeCustomerId non rattaché.",
                        donation.Id, session.CustomerEmail, donation.User.Email);
                }
            }

            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync(
                "DONATION_COMPLETED",
                donation.UserId ?? 0,
                $"Donation #{donation.Id} – {donation.AmountCents / 100}€ ({donation.Type}) complétée.");
        }

        private async Task HandleSubscriptionDeletedAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Subscription subscription)
                return;

            Donation? donation = await _context.Donations
                .Where(d => d.StripeSubscriptionId == subscription.Id)
                .OrderByDescending(d => d.CreatedAt)
                .FirstOrDefaultAsync(ct);

            if (donation == null)
                return;

            donation.Status = DonationStatus.Cancelled;
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync(
                "DONATION_SUBSCRIPTION_CANCELLED",
                donation.UserId ?? 0,
                $"Souscription {subscription.Id} annulée.");
        }

        private async Task HandleChargeRefundedAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Charge charge)
                return;

            Donation? donation = await _context.Donations
                .FirstOrDefaultAsync(d => d.StripePaymentIntentId == charge.PaymentIntentId, ct);

            if (donation == null)
                return;

            donation.Status = DonationStatus.Refunded;
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync(
                "DONATION_REFUNDED",
                donation.UserId ?? 0,
                $"Donation #{donation.Id} remboursée.");
        }

        public async Task<string> CreateBillingPortalSessionAsync(int userId, CancellationToken ct = default)
        {
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
                ?? throw new InvalidOperationException("Utilisateur introuvable.");

            if (string.IsNullOrEmpty(user.StripeCustomerId))
                throw new InvalidOperationException("Aucun compte client Stripe associé. Faites d'abord un don.");

            string returnUrl = _config["Stripe:CancelUrl"]?.Split('?')[0].Replace("/cancel", "/history")
                ?? throw new InvalidOperationException("Stripe:CancelUrl manquant");

            Stripe.BillingPortal.SessionCreateOptions options = new()
            {
                Customer = user.StripeCustomerId,
                ReturnUrl = returnUrl
            };

            Stripe.BillingPortal.Session session = await CreatePortalSessionAsync(options, ct);

            return session.Url;
        }

        // -----------------------------------------------------------------------------------------
        // Seams SDK Stripe : uniques points de contact réseau, surchargés dans les tests unitaires.
        // Exclus de la couverture : un appel SDK pur n'est pas testable sans réseau/compte Stripe,
        // et un wrapper d'interface complet n'apporterait aucune logique métier supplémentaire.
        // -----------------------------------------------------------------------------------------

        /// <summary>Appel SDK pur : création de la session Checkout (réseau Stripe).</summary>
        [ExcludeFromCodeCoverage]
        protected virtual Task<Session> CreateSessionAsync(SessionCreateOptions options, CancellationToken ct) =>
            new SessionService().CreateAsync(options, cancellationToken: ct);

        /// <summary>Appel SDK pur : création de la session du portail de facturation (réseau Stripe).</summary>
        [ExcludeFromCodeCoverage]
        protected virtual Task<Stripe.BillingPortal.Session> CreatePortalSessionAsync(
            Stripe.BillingPortal.SessionCreateOptions options, CancellationToken ct) =>
            new Stripe.BillingPortal.SessionService().CreateAsync(options, cancellationToken: ct);
    }
}
