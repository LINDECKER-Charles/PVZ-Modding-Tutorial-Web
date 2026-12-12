using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Stripe;
using Stripe.Checkout;

namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    /// <summary>
    /// Dons par Stripe Checkout : création de session, portail de facturation et traitement des
    /// webhooks. Chaque événement est appliqué au plus une fois : ses effets et son marqueur
    /// <see cref="ProcessedStripeEvent"/> sont validés dans la même transaction.
    /// </summary>
    public class StripeService : IStripeService
    {
        private const string Currency = "eur";
        private const int EmailMaxLength = 254;

        // Checkout : statuts de paiement d'une session réglée (les moyens différés arrivent « unpaid »).
        private const string PaymentStatusPaid = "paid";
        private const string PaymentStatusNoPaymentRequired = "no_payment_required";

        private const string ProcessedEventIdIndex = "IX_ProcessedStripeEvents_EventId";

        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IStripeWebhookVerifier _webhookVerifier;
        private readonly IAuditLogger _auditLogger;
        private readonly ILogger<StripeService> _logger;
        private IStripeClient? _client;

        public StripeService(
            AppDbContext context,
            IConfiguration config,
            IStripeWebhookVerifier webhookVerifier,
            IAuditLogger auditLogger,
            ILogger<StripeService> logger)
        {
            _context = context;
            _config = config;
            _webhookVerifier = webhookVerifier;
            _auditLogger = auditLogger;
            _logger = logger;
        }

        /// <summary>Client Stripe de l'instance (aucun état global partagé entre requêtes).</summary>
        private IStripeClient Client => _client ??= new StripeClient(RequireSetting("Stripe:SecretKey"));

        public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
            int amountCents,
            DonationType type,
            int? userId,
            string? email,
            string? language,
            CancellationToken ct = default)
        {
            RequireSetting("Stripe:SecretKey");

            int min = _config.GetValue<int?>("Stripe:MinAmountCents") ?? 100;
            int max = _config.GetValue<int?>("Stripe:MaxAmountCents") ?? 50000;

            if (amountCents < min || amountCents > max)
                throw new ArgumentException($"Montant hors limite ({min / 100}€ – {max / 100}€).");

            User? user = userId.HasValue
                ? await _context.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct)
                : null;

            // Connecté : l'e-mail fourni par le client est IGNORÉ (pas d'usurpation possible).
            string? effectiveEmail = user?.Email ?? await ResolveAnonymousEmailAsync(email, ct);
            DonationReturnUrls urls = DonationReturnUrls.For(
                RequireSetting("App:BaseUrl"), language, user?.PreferredLanguage);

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
                SuccessUrl = urls.Success,
                CancelUrl = urls.Cancel,
                LineItems = new List<SessionLineItemOptions>
                {
                    new()
                    {
                        Quantity = 1,
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = Currency,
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
                    { "userId", userId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty },
                    { "type", type.ToString() }
                }
            };

            // Client Stripe existant réutilisé (utilisateurs connectés) ; sinon e-mail prérempli.
            // Anonyme sans e-mail : Stripe le demande sur sa page, il est relevé au webhook.
            if (!string.IsNullOrEmpty(user?.StripeCustomerId))
                options.Customer = user.StripeCustomerId;
            else if (!string.IsNullOrEmpty(effectiveEmail))
                options.CustomerEmail = effectiveEmail;

            Session session = await CreateSessionAsync(options, ct);

            Donation donation = new()
            {
                UserId = userId,
                Email = effectiveEmail ?? string.Empty,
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
                $"Session {session.Id} créée pour {FormatAmount(amountCents)} ({type})");

            return new CheckoutSessionResult(session.Url, session.Id);
        }

        /// <summary>
        /// E-mail d'un don anonyme : facultatif ; s'il est fourni, il doit être valide et
        /// n'appartenir à aucun compte (sinon un anonyme pourrait viser l'adresse d'un membre).
        /// </summary>
        private async Task<string?> ResolveAnonymousEmailAsync(string? email, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(email))
                return null;

            string trimmed = email.Trim();
            if (trimmed.Length > EmailMaxLength || !new EmailAddressAttribute().IsValid(trimmed))
                throw new ArgumentException("Email invalide.");

            bool emailBelongsToExistingUser = await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.Email == trimmed, ct);
            if (emailBelongsToExistingUser)
                throw new ArgumentException("Connectez-vous pour utiliser cette adresse.");

            return trimmed;
        }

        public async Task HandleWebhookAsync(string payload, string signatureHeader, CancellationToken ct = default)
        {
            Event stripeEvent = _webhookVerifier.Verify(payload, signatureHeader);

            bool alreadyProcessed = await _context.ProcessedStripeEvents
                .AnyAsync(e => e.EventId == stripeEvent.Id, ct);
            if (alreadyProcessed)
            {
                _logger.LogInformation("Événement Stripe {EventId} déjà traité, ignoré.", stripeEvent.Id);
                return;
            }

            DonationAudit? audit = stripeEvent.Type switch
            {
                // async_payment_succeeded : moyen différé (SEPA…) finalement encaissé.
                EventTypes.CheckoutSessionCompleted or EventTypes.CheckoutSessionAsyncPaymentSucceeded =>
                    await OnCheckoutSettledAsync(stripeEvent, ct),
                EventTypes.CheckoutSessionAsyncPaymentFailed => await OnAsyncPaymentFailedAsync(stripeEvent, ct),
                EventTypes.CheckoutSessionExpired => await OnCheckoutExpiredAsync(stripeEvent, ct),
                EventTypes.CustomerSubscriptionDeleted => await OnSubscriptionDeletedAsync(stripeEvent, ct),
                EventTypes.ChargeRefunded => await OnChargeRefundedAsync(stripeEvent, ct),
                EventTypes.ChargeDisputeCreated => await OnDisputeCreatedAsync(stripeEvent, ct),
                _ => null
            };

            _context.ProcessedStripeEvents.Add(new ProcessedStripeEvent
            {
                EventId = stripeEvent.Id,
                EventType = stripeEvent.Type,
                ProcessedAt = DateTime.UtcNow
            });

            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (IsDuplicateEvent(ex))
            {
                // Livraison concurrente du même événement : l'autre requête a déjà tout validé.
                _logger.LogInformation("Événement Stripe {EventId} traité en parallèle, doublon ignoré.", stripeEvent.Id);
                return;
            }

            if (audit is not null)
                await _auditLogger.LogAsync(audit.Action, audit.UserId ?? 0, audit.Message);
        }

        private async Task<DonationAudit?> OnCheckoutSettledAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Session session)
                return null;

            Donation? donation = await FindBySessionAsync(session.Id, includeUser: true, ct);
            if (donation is null)
                return null;

            AttachStripeReferences(donation, session);

            if (session.PaymentStatus is not (PaymentStatusPaid or PaymentStatusNoPaymentRequired))
            {
                _logger.LogInformation(
                    "Donation {DonationId} : paiement différé, en attente de confirmation Stripe.", donation.Id);
                return null;
            }

            if (donation.Status == DonationStatus.Completed)
                return null;

            donation.Status = DonationStatus.Completed;
            donation.CompletedAt = DateTime.UtcNow;

            if (donation.User is { } user)
            {
                // Don rattaché côté serveur au compte authentifié lors de la création de session.
                user.SupporterSince ??= DateTime.UtcNow;
                LinkStripeCustomer(user, session, donation.Id);
            }

            return new DonationAudit(
                "DONATION_COMPLETED",
                donation.UserId,
                $"Donation #{donation.Id} – {FormatAmount(donation.AmountCents)} ({donation.Type}) complétée.");
        }

        /// <summary>
        /// Rattache le client Stripe au compte : il ouvre l'accès au portail de facturation, donc
        /// uniquement si l'e-mail saisi chez Stripe est celui du compte.
        /// </summary>
        private void LinkStripeCustomer(User user, Session session, int donationId)
        {
            if (!string.IsNullOrEmpty(user.StripeCustomerId) || string.IsNullOrEmpty(session.CustomerId))
                return;

            string? stripeEmail = session.CustomerDetails?.Email ?? session.CustomerEmail;
            if (string.Equals(stripeEmail, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                user.StripeCustomerId = session.CustomerId;
                return;
            }

            _logger.LogWarning(
                "Donation {DonationId} : e-mail Stripe différent de celui du compte, client Stripe non rattaché.",
                donationId);
        }

        private static void AttachStripeReferences(Donation donation, Session session)
        {
            donation.StripeCustomerId ??= session.CustomerId;
            donation.StripePaymentIntentId ??= session.PaymentIntentId;
            donation.StripeSubscriptionId ??= session.SubscriptionId;

            string? stripeEmail = session.CustomerDetails?.Email ?? session.CustomerEmail;
            if (string.IsNullOrEmpty(donation.Email)
                && !string.IsNullOrEmpty(stripeEmail)
                && stripeEmail.Length <= EmailMaxLength)
            {
                donation.Email = stripeEmail;
            }
        }

        private async Task<DonationAudit?> OnAsyncPaymentFailedAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Session session)
                return null;

            Donation? donation = await FindBySessionAsync(session.Id, includeUser: false, ct);
            if (donation is not { Status: DonationStatus.Pending })
                return null;

            donation.Status = DonationStatus.Failed;
            return new DonationAudit(
                "DONATION_FAILED",
                donation.UserId,
                $"Donation #{donation.Id} : paiement différé refusé.");
        }

        private async Task<DonationAudit?> OnCheckoutExpiredAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Session session)
                return null;

            // Session abandonnée (annulation ou délai dépassé) : le don ne reste pas « en attente ».
            Donation? donation = await FindBySessionAsync(session.Id, includeUser: false, ct);
            if (donation is { Status: DonationStatus.Pending })
                donation.Status = DonationStatus.Cancelled;
            return null;
        }

        private async Task<DonationAudit?> OnSubscriptionDeletedAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Subscription subscription)
                return null;

            Donation? donation = await _context.Donations
                .Where(d => d.StripeSubscriptionId == subscription.Id)
                .OrderByDescending(d => d.CreatedAt)
                .FirstOrDefaultAsync(ct);
            if (donation is null)
                return null;

            donation.Status = DonationStatus.Cancelled;
            return new DonationAudit(
                "DONATION_SUBSCRIPTION_CANCELLED",
                donation.UserId,
                $"Souscription {subscription.Id} annulée.");
        }

        private async Task<DonationAudit?> OnChargeRefundedAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Charge charge)
                return null;

            Donation? donation = await FindByPaymentIntentAsync(charge.PaymentIntentId, ct);
            if (donation is null)
                return null;

            if (!charge.Refunded)
            {
                return new DonationAudit(
                    "DONATION_PARTIALLY_REFUNDED",
                    donation.UserId,
                    $"Donation #{donation.Id} : remboursement partiel ({FormatAmount(charge.AmountRefunded)}).");
            }

            donation.Status = DonationStatus.Refunded;
            return new DonationAudit("DONATION_REFUNDED", donation.UserId, $"Donation #{donation.Id} remboursée.");
        }

        private async Task<DonationAudit?> OnDisputeCreatedAsync(Event stripeEvent, CancellationToken ct)
        {
            if (stripeEvent.Data.Object is not Dispute dispute)
                return null;

            Donation? donation = await FindByPaymentIntentAsync(dispute.PaymentIntentId, ct);
            if (donation is null)
                return null;

            // Traçabilité seulement : le litige se traite dans le tableau de bord Stripe.
            return new DonationAudit(
                "DONATION_DISPUTED",
                donation.UserId,
                $"Donation #{donation.Id} contestée ({dispute.Reason}).");
        }

        private Task<Donation?> FindBySessionAsync(string sessionId, bool includeUser, CancellationToken ct)
        {
            IQueryable<Donation> donations = includeUser
                ? _context.Donations.Include(d => d.User)
                : _context.Donations;
            return donations.FirstOrDefaultAsync(d => d.StripeSessionId == sessionId, ct);
        }

        // Garde indispensable : sans elle, « = NULL » viserait un don quelconque sans PaymentIntent.
        private async Task<Donation?> FindByPaymentIntentAsync(string? paymentIntentId, CancellationToken ct) =>
            string.IsNullOrEmpty(paymentIntentId)
                ? null
                : await _context.Donations.FirstOrDefaultAsync(d => d.StripePaymentIntentId == paymentIntentId, ct);

        public async Task<string> CreateBillingPortalSessionAsync(int userId, string? language, CancellationToken ct = default)
        {
            RequireSetting("Stripe:SecretKey");

            User user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
                ?? throw new InvalidOperationException("Utilisateur introuvable.");

            if (string.IsNullOrEmpty(user.StripeCustomerId))
                throw new InvalidOperationException("Aucun compte client Stripe associé. Faites d'abord un don.");

            Stripe.BillingPortal.SessionCreateOptions options = new()
            {
                Customer = user.StripeCustomerId,
                ReturnUrl = DonationReturnUrls.For(
                    RequireSetting("App:BaseUrl"), language, user.PreferredLanguage).History
            };

            Stripe.BillingPortal.Session session = await CreatePortalSessionAsync(options, ct);

            return session.Url;
        }

        private string RequireSetting(string key)
        {
            string? value = _config[key];
            return string.IsNullOrWhiteSpace(value) ? throw new PaymentsUnavailableException(key) : value;
        }

        private static bool IsDuplicateEvent(DbUpdateException ex) =>
            ex.InnerException is PostgresException pg
            && pg.SqlState == PostgresErrorCodes.UniqueViolation
            && string.Equals(pg.ConstraintName, ProcessedEventIdIndex, StringComparison.Ordinal);

        private static string FormatAmount(long cents) =>
            (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " €";

        private sealed record DonationAudit(string Action, int? UserId, string Message);

        // -----------------------------------------------------------------------------------------
        // Seams SDK Stripe : uniques points de contact réseau, surchargés dans les tests unitaires.
        // Exclus de la couverture : un appel SDK pur n'est pas testable sans réseau/compte Stripe,
        // et un wrapper d'interface complet n'apporterait aucune logique métier supplémentaire.
        // -----------------------------------------------------------------------------------------

        /// <summary>Appel SDK pur : création de la session Checkout (réseau Stripe).</summary>
        [ExcludeFromCodeCoverage]
        protected virtual Task<Session> CreateSessionAsync(SessionCreateOptions options, CancellationToken ct) =>
            new SessionService(Client).CreateAsync(options, cancellationToken: ct);

        /// <summary>Appel SDK pur : création de la session du portail de facturation (réseau Stripe).</summary>
        [ExcludeFromCodeCoverage]
        protected virtual Task<Stripe.BillingPortal.Session> CreatePortalSessionAsync(
            Stripe.BillingPortal.SessionCreateOptions options, CancellationToken ct) =>
            new Stripe.BillingPortal.SessionService(Client).CreateAsync(options, cancellationToken: ct);
    }
}
