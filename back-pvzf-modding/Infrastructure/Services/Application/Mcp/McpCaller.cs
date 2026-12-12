using System.Globalization;
using System.Security.Claims;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;

namespace BoilerplateJWT.Infrastructure.Services.Application.Mcp
{
    /// <summary>
    /// Identité d'un appel MCP authentifié : le jeton et l'administrateur propriétaire sous l'identité
    /// duquel l'IA agit. Les scopes portés sont déjà les scopes EFFECTIFS (plafonnés par le rôle courant
    /// du propriétaire et la lecture seule) : il suffit de tester leur présence.
    /// <para>
    /// Le principal émis reprend les claims standard du site (<see cref="ClaimTypes.NameIdentifier"/>,
    /// <see cref="ClaimTypes.Role"/>, langue) : les services applicatifs qui lisent l'identité depuis le
    /// <c>HttpContext</c> voient donc le propriétaire, avec son rôle relu en base à chaque requête.
    /// </para>
    /// </summary>
    public sealed record McpCaller(
        int TokenId,
        string TokenName,
        int OwnerId,
        string OwnerRole,
        string OwnerLanguage,
        IReadOnlySet<string> Scopes,
        bool ReadOnly,
        DateTime ExpiresAt)
    {
        public const string AuthenticationScheme = "McpToken";

        public const string TokenIdClaim = "mcp_token_id";
        public const string TokenNameClaim = "mcp_token_name";
        public const string ScopeClaim = "mcp_scope";
        public const string ReadOnlyClaim = "mcp_read_only";
        public const string ExpiresAtClaim = "mcp_expires_at";

        /// <summary>Vrai si le scope est effectif (le pseudo-scope <see cref="McpScopes.Identity"/> l'est toujours).</summary>
        public bool Has(string scope) => scope == McpScopes.Identity || Scopes.Contains(scope);

        public ClaimsPrincipal ToPrincipal()
        {
            List<Claim> claims = new()
            {
                new Claim(ClaimTypes.NameIdentifier, OwnerId.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Role, OwnerRole),
                new Claim(JwtService.LangClaim, OwnerLanguage),
                new Claim(TokenIdClaim, TokenId.ToString(CultureInfo.InvariantCulture)),
                new Claim(TokenNameClaim, TokenName),
                new Claim(ReadOnlyClaim, ReadOnly ? "true" : "false"),
                new Claim(ExpiresAtClaim, ExpiresAt.ToString("O", CultureInfo.InvariantCulture)),
            };
            claims.AddRange(Scopes.Select(s => new Claim(ScopeClaim, s)));

            return new ClaimsPrincipal(new ClaimsIdentity(claims, AuthenticationScheme));
        }

        /// <summary>
        /// Relit l'appelant depuis un principal émis par le schéma MCP ; <c>null</c> pour tout autre
        /// principal (cookie de session du site, anonyme…) : aucune confusion d'identité possible.
        /// </summary>
        public static McpCaller? FromPrincipal(ClaimsPrincipal? principal)
        {
            ClaimsIdentity? identity = principal?.Identities.FirstOrDefault(i =>
                i.IsAuthenticated && i.AuthenticationType == AuthenticationScheme);
            if (identity == null)
                return null;

            if (!int.TryParse(identity.FindFirst(ClaimTypes.NameIdentifier)?.Value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out int ownerId) ||
                !int.TryParse(identity.FindFirst(TokenIdClaim)?.Value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out int tokenId))
                return null;

            DateTime.TryParse(identity.FindFirst(ExpiresAtClaim)?.Value, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out DateTime expiresAt);

            return new McpCaller(
                tokenId,
                identity.FindFirst(TokenNameClaim)?.Value ?? string.Empty,
                ownerId,
                identity.FindFirst(ClaimTypes.Role)?.Value ?? Roles.User,
                identity.FindFirst(JwtService.LangClaim)?.Value ?? "en",
                identity.FindAll(ScopeClaim).Select(c => c.Value).ToHashSet(StringComparer.Ordinal),
                identity.FindFirst(ReadOnlyClaim)?.Value == "true",
                expiresAt);
        }
    }
}
