using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using ModelContextProtocol;

namespace BoilerplateJWT.API_Layer.Mcp
{
    public interface IMcpCallerAccessor
    {
        /// <summary>Appelant MCP de la requête courante ; lève si la requête n'est pas authentifiée par jeton MCP.</summary>
        McpCaller Caller { get; }
    }

    /// <summary>
    /// Résout l'appelant depuis le principal de la requête HTTP. En mode Streamable HTTP sans état,
    /// chaque message JSON-RPC est traité dans la requête HTTP qui le porte : le principal est celui
    /// posé par la passerelle MCP (jamais le cookie de session du site, cf. <see cref="McpCaller.FromPrincipal"/>).
    /// </summary>
    public sealed class McpCallerAccessor(IHttpContextAccessor httpContextAccessor) : IMcpCallerAccessor
    {
        public McpCaller Caller =>
            McpCaller.FromPrincipal(httpContextAccessor.HttpContext?.User)
            ?? throw new McpException("Unauthenticated MCP request.");
    }
}
