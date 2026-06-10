using System.Text;
using BoilerplateJWT.API_Layer.Controllers.Payments;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Payments;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Payments
{
    public class DonationControllerTests
    {
        private sealed class FakeStripeService : IStripeService
        {
            public CheckoutSessionResult Checkout = new("https://checkout", "sess_1");
            public string PortalUrl = "https://portal";
            public bool WebhookHandled;
            public Exception? WebhookThrows;

            public Task<CheckoutSessionResult> CreateCheckoutSessionAsync(int amountCents, DonationType type, int? userId, string? email, CancellationToken ct = default)
                => Task.FromResult(Checkout);

            public Task HandleWebhookAsync(string payload, string signatureHeader, CancellationToken ct = default)
            {
                if (WebhookThrows != null) throw WebhookThrows;
                WebhookHandled = true;
                return Task.CompletedTask;
            }

            public Task<string> CreateBillingPortalSessionAsync(int userId, CancellationToken ct = default) => Task.FromResult(PortalUrl);
        }

        private sealed class FakeDonationService : IDonationService
        {
            public PagedResult<DonationSummary> Donations = new(new List<DonationSummary>(), 0, 20, 0);
            public SupporterStatusResponse? Status = new(true, DateTime.UtcNow, 30);

            public Task<PagedResult<DonationSummary>> GetMyDonationsAsync(int userId, int limit, int offset, CancellationToken ct = default) => Task.FromResult(Donations);
            public Task<SupporterStatusResponse?> GetSupporterStatusAsync(int userId, CancellationToken ct = default) => Task.FromResult(Status);
        }

        private static DonationController Make(FakeStripeService? stripe = null, FakeDonationService? donation = null,
            int? userId = 3, HttpContext? ctx = null)
        {
            DonationController controller = new(stripe ?? new FakeStripeService(), donation ?? new FakeDonationService());
            controller.WithUser(userId.HasValue ? ControllerTestHelpers.MakePrincipal(userId, Roles.User) : ControllerTestHelpers.Anonymous(),
                ctx);
            return controller;
        }

        private static HttpContext WebhookContext(string body, string? signature, long? contentLength = null)
        {
            DefaultHttpContext ctx = new();
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            ctx.Request.Body = new MemoryStream(bytes);
            ctx.Request.ContentLength = contentLength ?? bytes.Length;
            if (signature != null)
                ctx.Request.Headers["Stripe-Signature"] = signature;
            return ctx;
        }

        [Fact]
        public async Task CreateCheckout_ReturnsOk_WithUrl()
        {
            IActionResult result = await Make().CreateCheckout(new CreateCheckoutRequest(500, DonationType.Oneshot, null), default);
            CreateCheckoutResponse body = ControllerTestHelpers.OkValue<CreateCheckoutResponse>(result);
            Assert.Equal("https://checkout", body.Url);
        }

        [Fact]
        public async Task Webhook_MissingSignature_ReturnsBadRequest()
        {
            DonationController controller = Make(ctx: WebhookContext("{}", signature: null));
            Assert.IsType<BadRequestObjectResult>(await controller.Webhook(default));
        }

        [Fact]
        public async Task Webhook_PayloadTooLarge_DeclaredContentLength_ReturnsBadRequest()
        {
            DonationController controller = Make(ctx: WebhookContext("{}", "sig", contentLength: 64 * 1024 + 1));
            Assert.IsType<BadRequestObjectResult>(await controller.Webhook(default));
        }

        [Fact]
        public async Task Webhook_Valid_ReturnsOk_AndHandles()
        {
            FakeStripeService stripe = new();
            DonationController controller = Make(stripe, ctx: WebhookContext("{\"x\":1}", "sig"));
            IActionResult result = await controller.Webhook(default);
            Assert.IsType<OkResult>(result);
            Assert.True(stripe.WebhookHandled);
        }

        [Fact]
        public async Task GetMyDonations_Authenticated_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<PagedResult<DonationSummary>>(await Make().GetMyDonations());
        }

        [Fact]
        public async Task GetMyDonations_Anonymous_ReturnsUnauthorized()
        {
            Assert.IsType<UnauthorizedResult>(await Make(userId: null).GetMyDonations());
        }

        [Fact]
        public async Task CreatePortalSession_Authenticated_And_Anonymous()
        {
            ControllerTestHelpers.OkValue<PortalSessionResponse>(await Make().CreatePortalSession(default));
            Assert.IsType<UnauthorizedResult>(await Make(userId: null).CreatePortalSession(default));
        }

        [Fact]
        public async Task GetSupporterStatus_Found_NotFound_Unauthorized()
        {
            ControllerTestHelpers.OkValue<SupporterStatusResponse>(await Make().GetSupporterStatus(default));

            FakeDonationService missing = new() { Status = null };
            Assert.IsType<NotFoundResult>(await Make(donation: missing).GetSupporterStatus(default));

            Assert.IsType<UnauthorizedResult>(await Make(userId: null).GetSupporterStatus(default));
        }
    }
}
