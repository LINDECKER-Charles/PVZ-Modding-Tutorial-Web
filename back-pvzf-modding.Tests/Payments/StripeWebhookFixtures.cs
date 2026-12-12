using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BoilerplateJWT.Tests.Payments
{
    /// <summary>
    /// Événements webhook Stripe signés comme le fait Stripe : en-tête
    /// <c>t=&lt;unix&gt;,v1=hex(HMAC-SHA256(secret, "&lt;t&gt;.&lt;payload&gt;"))</c>. Les tests passent ainsi
    /// par la vraie vérification de signature et la vraie désérialisation de Stripe.net.
    /// </summary>
    internal static class StripeWebhookFixtures
    {
        public const string Secret = "whsec_test_fixture_secret";
        public static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

        private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

        public static string Sign(string payload, string secret = Secret, DateTimeOffset? at = null)
        {
            long timestamp = (at ?? Now).ToUnixTimeSeconds();
            using HMACSHA256 hmac = new(Encoding.UTF8.GetBytes(secret));
            string v1 = Convert.ToHexStringLower(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{payload}")));
            return $"t={timestamp},v1={v1}";
        }

        public static string Event(string id, string type, object dataObject) =>
            JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["id"] = id,
                ["object"] = "event",
                ["api_version"] = "2025-10-29.clover",
                ["created"] = Now.ToUnixTimeSeconds(),
                ["livemode"] = false,
                ["pending_webhooks"] = 1,
                // Toujours présent dans un vrai événement ; Stripe.net le lit sans garde.
                ["request"] = new Dictionary<string, object?> { ["id"] = null, ["idempotency_key"] = null },
                ["type"] = type,
                ["data"] = new Dictionary<string, object?> { ["object"] = dataObject },
            }, Json);

        public static Dictionary<string, object?> CheckoutSession(
            string sessionId,
            string paymentStatus = "paid",
            string? customerId = "cus_test_1",
            string? paymentIntentId = "pi_test_1",
            string? subscriptionId = null,
            string? customerEmail = null,
            string? detailsEmail = null) => new()
        {
            ["id"] = sessionId,
            ["object"] = "checkout.session",
            ["mode"] = subscriptionId is null ? "payment" : "subscription",
            ["status"] = "complete",
            ["payment_status"] = paymentStatus,
            ["customer"] = customerId,
            ["payment_intent"] = paymentIntentId,
            ["subscription"] = subscriptionId,
            ["customer_email"] = customerEmail,
            ["customer_details"] = detailsEmail is null ? null : new Dictionary<string, object?> { ["email"] = detailsEmail },
            ["amount_total"] = 500,
            ["currency"] = "eur",
        };

        public static Dictionary<string, object?> Charge(string? paymentIntentId, bool refunded, long amount = 500, long amountRefunded = 500) => new()
        {
            ["id"] = "ch_test_1",
            ["object"] = "charge",
            ["payment_intent"] = paymentIntentId,
            ["refunded"] = refunded,
            ["amount"] = amount,
            ["amount_refunded"] = amountRefunded,
            ["currency"] = "eur",
        };

        public static Dictionary<string, object?> Dispute(string paymentIntentId) => new()
        {
            ["id"] = "dp_test_1",
            ["object"] = "dispute",
            ["payment_intent"] = paymentIntentId,
            ["reason"] = "fraudulent",
            ["status"] = "needs_response",
            ["amount"] = 500,
            ["currency"] = "eur",
        };

        public static Dictionary<string, object?> Subscription(string subscriptionId) => new()
        {
            ["id"] = subscriptionId,
            ["object"] = "subscription",
            ["status"] = "canceled",
        };
    }
}
