using System.Net;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Mcp;

namespace BoilerplateJWT.Infrastructure.Services.Application.Mcp
{
    /// <summary>Motif d'échec d'authentification MCP (journalisé, jamais renvoyé en détail au client).</summary>
    public enum McpAuthFailure
    {
        None,
        Missing,
        Malformed,
        Unknown,
        Revoked,
        Expired,
        OwnerNotAllowed,
        IpNotAllowed
    }

    public sealed record McpAuthenticationResult(McpCaller? Caller, McpAuthFailure Failure, int? TokenId)
    {
        public bool Succeeded => Caller != null;

        public static McpAuthenticationResult Ok(McpCaller caller) => new(caller, McpAuthFailure.None, caller.TokenId);
        public static McpAuthenticationResult Fail(McpAuthFailure failure, int? tokenId = null) => new(null, failure, tokenId);
    }

    /// <summary>
    /// Cycle de vie des jetons MCP (émission, liste, révocation, journal d'utilisation) et
    /// authentification des requêtes MCP. Les jetons d'un administrateur ne sont visibles et
    /// révocables que par lui-même ou par un SUPER_ADMIN.
    /// </summary>
    public interface IMcpTokenService
    {
        /// <summary>
        /// Émet un jeton. Les scopes doivent exister et être couverts par le rôle de l'émetteur ;
        /// expiration obligatoire et plafonnée. Data = jeton + secret (affiché une seule fois).
        /// </summary>
        Task<ServiceResult<McpTokenCreated>> CreateAsync(
            int actorId, string? actorRole, CreateMcpTokenRequest request, CancellationToken ct = default);

        /// <summary>Jetons de l'appelant ; tous les jetons si <paramref name="allOwners"/> et SUPER_ADMIN.</summary>
        Task<IReadOnlyList<McpTokenItem>> ListAsync(
            int actorId, string? actorRole, bool allOwners, CancellationToken ct = default);

        /// <summary>Révocation définitive (idempotente). Propriétaire ou SUPER_ADMIN.</summary>
        Task<ServiceResult> RevokeAsync(int actorId, string? actorRole, int tokenId, CancellationToken ct = default);

        /// <summary>Entrées du journal d'audit rattachées au jeton (appels d'outils, refus, cycle de vie).</summary>
        Task<ServiceResult<McpUsagePage>> GetUsageAsync(
            int actorId, string? actorRole, int tokenId, int limit, int offset, CancellationToken ct = default);

        /// <summary>
        /// Authentifie un secret présenté en Bearer : empreinte, comparaison en temps constant, état du
        /// jeton, rôle COURANT du propriétaire, restriction d'IP. En cas de succès, enregistre la
        /// dernière utilisation (date, IP) et incrémente le compteur.
        /// </summary>
        Task<McpAuthenticationResult> AuthenticateAsync(string? rawToken, IPAddress? remoteIp, CancellationToken ct = default);
    }
}
