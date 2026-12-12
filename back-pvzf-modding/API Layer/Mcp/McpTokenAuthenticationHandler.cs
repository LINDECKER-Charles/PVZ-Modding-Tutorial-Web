using System.Text.Encodings.Web;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.API_Layer.Mcp
{
    /// <summary>
    /// Schéma d'authentification du serveur MCP : UNIQUEMENT <c>Authorization: Bearer pvzfmcp_…</c>.
    /// Ne lit jamais le cookie de session du site ; un JWT de session présenté en Bearer est rejeté
    /// (forme invalide) sans même interroger la base.
    /// </summary>
    public sealed class McpTokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IMcpTokenService tokens)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        /// <summary>Clé <c>HttpContext.Items</c> du résultat détaillé (motif d'échec, jeton) pour l'audit.</summary>
        public const string ResultItemKey = "mcp.auth.result";

        private const string BearerPrefix = "Bearer ";
        private const string Realm = "pvzf-mcp";

        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            string? header = Request.Headers.Authorization;
            string? secret = header != null && header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase)
                ? header[BearerPrefix.Length..].Trim()
                : null;

            McpAuthenticationResult result = await tokens.AuthenticateAsync(
                secret, Context.Connection.RemoteIpAddress, Context.RequestAborted);
            Context.Items[ResultItemKey] = result;

            if (result.Failure == McpAuthFailure.Missing)
                return AuthenticateResult.NoResult();

            return result.Caller is { } caller
                ? AuthenticateResult.Success(new AuthenticationTicket(caller.ToPrincipal(), Scheme.Name))
                : AuthenticateResult.Fail("invalid_token");
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            bool missing = Context.Items[ResultItemKey] is McpAuthenticationResult { Failure: McpAuthFailure.Missing } or null;
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            // RFC 6750 : pas de code d'erreur quand aucun jeton n'a été présenté.
            Response.Headers.WWWAuthenticate = missing
                ? $"Bearer realm=\"{Realm}\""
                : $"Bearer realm=\"{Realm}\", error=\"invalid_token\"";
            return Task.CompletedTask;
        }
    }
}
