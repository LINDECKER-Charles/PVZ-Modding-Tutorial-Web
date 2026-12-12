using System.ComponentModel;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>Introspection du jeton : identité d'action et droits effectifs.</summary>
    [McpServerToolType]
    public sealed class IdentityTools(IMcpCallerAccessor callers, McpResponder responder, McpToolCatalog catalog)
    {
        [McpServerTool(Name = "mcp_whoami", Title = "Who am I", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Returns the administrator this connection acts as, the token's effective scopes (already capped by the " +
                     "owner's current site role and read-only mode), its expiry and the tools it unlocks. Call it first.")]
        [McpScope(McpScopes.Identity)]
        public CallToolResult WhoAmI()
        {
            McpCaller caller = callers.Caller;
            return responder.Data(new
            {
                owner = new { id = caller.OwnerId, role = caller.OwnerRole, language = caller.OwnerLanguage },
                token = new { id = caller.TokenId, name = caller.TokenName, readOnly = caller.ReadOnly, expiresAt = caller.ExpiresAt },
                scopes = McpScopes.All.Where(s => caller.Has(s.Name)).Select(s => s.Name).ToList(),
                tools = catalog.ToolsFor(caller),
            });
        }
    }
}
