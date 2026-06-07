using System.Text.Json.Serialization;

namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public class AuditLogEntry
    {
        [JsonPropertyName("ts")]
        public DateTime Ts { get; set; }

        [JsonPropertyName("action")]
        public string Action { get; set; } = string.Empty;

        [JsonPropertyName("userId")]
        public int? UserId { get; set; }

        [JsonPropertyName("method")]
        public string? Method { get; set; }

        [JsonPropertyName("path")]
        public string? Path { get; set; }

        [JsonPropertyName("status")]
        public int? Status { get; set; }

        [JsonPropertyName("ip")]
        public string? Ip { get; set; }

        [JsonPropertyName("ua")]
        public string? Ua { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}
