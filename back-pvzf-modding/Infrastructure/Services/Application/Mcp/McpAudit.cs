using System.Globalization;

namespace BoilerplateJWT.Infrastructure.Services.Application.Mcp
{
    /// <summary>
    /// Conventions d'audit MCP (journal d'audit existant). Chaque message rattaché à un jeton commence
    /// par <see cref="TokenTag"/> : c'est la clé du journal d'utilisation par jeton (filtre par préfixe).
    /// Aucun secret ni contenu éditorial n'est journalisé.
    /// </summary>
    public static class McpAudit
    {
        public const string TokenCreated = "MCP_TOKEN_CREATED";
        public const string TokenRevoked = "MCP_TOKEN_REVOKED";
        public const string AuthFailed = "MCP_AUTH_FAILED";
        public const string RateLimited = "MCP_RATE_LIMITED";
        public const string ToolCall = "MCP_TOOL_CALL";

        /// <summary>Préfixe non ambigu (espace final : <c>token=1 </c> ne préfixe pas <c>token=12 </c>).</summary>
        public static string TokenTag(int tokenId) =>
            string.Create(CultureInfo.InvariantCulture, $"token={tokenId} ");
    }
}
