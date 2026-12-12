using System.Text.Json;
using System.Text.Json.Serialization;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;

namespace BoilerplateJWT.API_Layer.Mcp
{
    /// <summary>
    /// Mise en forme des résultats d'outils MCP.
    /// <para>
    /// Atténuation d'injection de prompt : toute donnée renvoyée (contenu rédigé par des membres
    /// compris) est encapsulée dans <c>&lt;untrusted-data&gt;…&lt;/untrusted-data&gt;</c>, et les
    /// instructions du serveur demandent au modèle de n'y suivre aucune consigne. Le JSON est produit
    /// avec l'encodeur par défaut de System.Text.Json, qui échappe <c>&lt;</c> et <c>&gt;</c> : un
    /// contenu ne peut donc pas refermer l'enveloppe.
    /// </para>
    /// </summary>
    public sealed class McpResponder
    {
        public const string EnvelopeOpen = "<untrusted-data source=\"pvzf-modding\">";
        public const string EnvelopeClose = "</untrusted-data>";

        /// <summary>Sérialisation des sorties : camelCase, enums snake_case (comme l'API REST), nulls omis.</summary>
        public static readonly JsonSerializerOptions OutputJson = new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
        };

        private readonly IOptionsMonitor<McpOptions> _options;

        public McpResponder(IOptionsMonitor<McpOptions> options)
        {
            _options = options;
        }

        public CallToolResult Data(object? payload)
        {
            string json = JsonSerializer.Serialize(payload, OutputJson);
            if (json.Length > _options.CurrentValue.MaxResultChars)
                return Error("Result too large: narrow the request (filters, smaller limit, pagination).");

            return new CallToolResult
            {
                Content = [new TextContentBlock { Text = $"{EnvelopeOpen}\n{json}\n{EnvelopeClose}" }],
            };
        }

        /// <summary>Page d'une liste déjà matérialisée (services sans pagination native).</summary>
        public CallToolResult Page<T>(IReadOnlyList<T> all, int limit, int offset, int maxLimit = McpPaging.MaxLimit)
        {
            (int l, int o) = McpPaging.Clamp(limit, offset, maxLimit);
            return Data(new { items = all.Skip(o).Take(l).ToList(), total = all.Count, limit = l, offset = o });
        }

        public CallToolResult Error(string message) => new()
        {
            IsError = true,
            Content = [new TextContentBlock { Text = message }],
        };

        public CallToolResult NotFound(string what) => Error($"{what} not found (or not visible to this token).");

        /// <summary>Échec métier : le message du service (déjà destiné à l'utilisateur) est relayé tel quel.</summary>
        public CallToolResult FromService(ServiceResult result, object? onSuccess = null) =>
            result.Success ? Data(onSuccess ?? new { ok = true, message = result.Message }) : Error(result.Message);

        public CallToolResult FromService<T>(ServiceResult<T> result, Func<T, object?> onSuccess) =>
            result.Success && result.Data is { } data ? Data(onSuccess(data)) : Error(result.Message);
    }

    public static class McpPaging
    {
        public const int MaxLimit = 100;

        public static (int Limit, int Offset) Clamp(int limit, int offset, int maxLimit = MaxLimit) =>
            (Math.Clamp(limit, 1, maxLimit), Math.Max(0, offset));
    }
}
