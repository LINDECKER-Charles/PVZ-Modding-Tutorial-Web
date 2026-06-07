using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos.Payments;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.API_Layer.Controllers.Payments
{
    [ApiController]
    [Route("api/[controller]")]
    public class DonationController : ControllerBase
    {
        private readonly IStripeService _stripeService;
        private readonly AppDbContext _context;
        private readonly ILogger<DonationController> _logger;

        public DonationController(
            IStripeService stripeService,
            AppDbContext context,
            ILogger<DonationController> logger)
        {
            _stripeService = stripeService;
            _context = context;
            _logger = logger;
        }

        [RateLimit(10, 60)]
        [HttpPost("checkout")]
        public async Task<IActionResult> CreateCheckout([FromBody] CreateCheckoutRequest request, CancellationToken ct)
        {
            int? userId = GetCurrentUserIdOrNull();

            try
            {
                CheckoutSessionResult result = await _stripeService.CreateCheckoutSessionAsync(
                    request.AmountCents,
                    request.Type,
                    userId,
                    request.Email,
                    ct);

                return Ok(new CreateCheckoutResponse(result.Url));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur création session Stripe");
                return StatusCode(500, new { message = "Impossible de créer la session de paiement." });
            }
        }

        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook(CancellationToken ct)
        {
            Request.EnableBuffering();
            using StreamReader reader = new(Request.Body, leaveOpen: true);
            string payload = await reader.ReadToEndAsync(ct);
            Request.Body.Position = 0;

            string signature = Request.Headers["Stripe-Signature"].ToString();
            if (string.IsNullOrEmpty(signature))
                return BadRequest(new { message = "Signature manquante." });

            try
            {
                await _stripeService.HandleWebhookAsync(payload, signature, ct);
                return Ok();
            }
            catch (UnauthorizedAccessException)
            {
                return Unauthorized();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur webhook Stripe");
                return StatusCode(500);
            }
        }

        [RateLimit(60, 1)]
        [Authorize]
        [HttpGet("my-donations")]
        public async Task<IActionResult> GetMyDonations()
        {
            int? userId = GetCurrentUserIdOrNull();
            if (!userId.HasValue)
                return Unauthorized();

            List<DonationSummary> donations = await _context.Donations
                .AsNoTracking()
                .Where(d => d.UserId == userId.Value)
                .OrderByDescending(d => d.CreatedAt)
                .Select(d => new DonationSummary(
                    d.Id,
                    d.AmountCents,
                    d.Currency,
                    d.Type,
                    d.Status,
                    d.CreatedAt,
                    d.CompletedAt,
                    d.StripeSubscriptionId != null && d.Status == DonationStatus.Completed
                ))
                .ToListAsync();

            return Ok(donations);
        }

        [Authorize]
        [RateLimit(10, 60)]
        [HttpPost("portal")]
        public async Task<IActionResult> CreatePortalSession(CancellationToken ct)
        {
            int? userId = GetCurrentUserIdOrNull();
            if (!userId.HasValue)
                return Unauthorized();

            try
            {
                string url = await _stripeService.CreateBillingPortalSessionAsync(userId.Value, ct);
                return Ok(new PortalSessionResponse(url));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur création session Billing Portal");
                return StatusCode(500, new { message = "Impossible d'ouvrir le portail de gestion." });
            }
        }

        [RateLimit(120, 1)]
        [Authorize]
        [HttpGet("supporter-status")]
        public async Task<IActionResult> GetSupporterStatus()
        {
            int? userId = GetCurrentUserIdOrNull();
            if (!userId.HasValue)
                return Unauthorized();

            User? user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId.Value);

            if (user == null)
                return NotFound();

            int? durationDays = user.SupporterSince.HasValue
                ? (int)(DateTime.UtcNow - user.SupporterSince.Value).TotalDays
                : null;

            return Ok(new SupporterStatusResponse(
                user.SupporterSince.HasValue,
                user.SupporterSince,
                durationDays));
        }

        private int? GetCurrentUserIdOrNull()
        {
            string? raw = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(raw, out int id) ? id : null;
        }
    }
}
