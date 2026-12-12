using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Payments;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BoilerplateJWT.API_Layer.Controllers.Payments
{
    [ApiController]
    [Route("api/[controller]")]
    public class DonationController : ControllerBase
    {
        // Borne de sécurité sur la taille du payload webhook : un body Stripe
        // légitime (event JSON) reste très en-deçà. Au-delà, on rejette sans lire
        // pour éviter une lecture mémoire non bornée (DoS).
        private const long MaxWebhookPayloadBytes = 64 * 1024;

        private readonly IStripeService _stripeService;
        private readonly IDonationService _donationService;

        public DonationController(
            IStripeService stripeService,
            IDonationService donationService)
        {
            _stripeService = stripeService;
            _donationService = donationService;
        }

        [RateLimit(10, 60)]
        [HttpPost("checkout")]
        public async Task<IActionResult> CreateCheckout([FromBody] CreateCheckoutRequest request, CancellationToken ct)
        {
            int? userId = User.GetUserIdOrNull();

            CheckoutSessionResult result = await _stripeService.CreateCheckoutSessionAsync(
                request.AmountCents,
                request.Type,
                userId,
                request.Email,
                request.Language,
                ct);

            return Ok(new CreateCheckoutResponse(result.Url));
        }

        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook(CancellationToken ct)
        {
            // Rejet précoce si la taille annoncée dépasse la borne (avant toute lecture).
            if (Request.ContentLength is long declared && declared > MaxWebhookPayloadBytes)
                return BadRequest(new { message = "Payload trop volumineux." });

            string signature = Request.Headers["Stripe-Signature"].ToString();
            if (string.IsNullOrEmpty(signature))
                return BadRequest(new { message = "Signature manquante." });

            Request.EnableBuffering();
            string payload;
            // Lecture bornée même sans Content-Length fiable : on plafonne à la borne + 1
            // pour détecter (et rejeter) un dépassement sans matérialiser tout le flux.
            using (StreamReader reader = new(Request.Body, leaveOpen: true))
            {
                char[] buffer = new char[MaxWebhookPayloadBytes + 1];
                int read = 0;
                int chunk;
                while (read < buffer.Length
                    && (chunk = await reader.ReadAsync(buffer.AsMemory(read, buffer.Length - read), ct)) > 0)
                {
                    read += chunk;
                }

                if (read > MaxWebhookPayloadBytes)
                {
                    Request.Body.Position = 0;
                    return BadRequest(new { message = "Payload trop volumineux." });
                }

                payload = new string(buffer, 0, read);
            }
            Request.Body.Position = 0;

            // Signature invalide : UnauthorizedAccessException -> 401 ; secret non configuré :
            // PaymentsUnavailableException -> 503 (handler global). Stripe rejoue tout non-2xx.
            await _stripeService.HandleWebhookAsync(payload, signature, ct);
            return Ok();
        }

        [RateLimit(60, 1)]
        [Authorize]
        [HttpGet("my-donations")]
        public async Task<IActionResult> GetMyDonations(
            [FromQuery] int limit = 20,
            [FromQuery] int offset = 0,
            CancellationToken ct = default)
        {
            int? userId = User.GetUserIdOrNull();
            if (!userId.HasValue)
                return Unauthorized();

            PagedResult<DonationSummary> donations =
                await _donationService.GetMyDonationsAsync(userId.Value, limit, offset, ct);

            return Ok(donations);
        }

        [Authorize]
        [RateLimit(10, 60)]
        [HttpPost("portal")]
        public async Task<IActionResult> CreatePortalSession(
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreatePortalRequest? request,
            CancellationToken ct)
        {
            int? userId = User.GetUserIdOrNull();
            if (!userId.HasValue)
                return Unauthorized();

            string url = await _stripeService.CreateBillingPortalSessionAsync(userId.Value, request?.Language, ct);
            return Ok(new PortalSessionResponse(url));
        }

        [RateLimit(120, 1)]
        [Authorize]
        [HttpGet("supporter-status")]
        public async Task<IActionResult> GetSupporterStatus(CancellationToken ct)
        {
            int? userId = User.GetUserIdOrNull();
            if (!userId.HasValue)
                return Unauthorized();

            SupporterStatusResponse? status = await _donationService.GetSupporterStatusAsync(userId.Value, ct);
            if (status == null)
                return NotFound();

            return Ok(status);
        }
    }
}
