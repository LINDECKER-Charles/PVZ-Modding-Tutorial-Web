using System.ComponentModel;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.Application.Moderation;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>
    /// Comptes membres, données personnelles minimisées : jamais d'e-mail, d'IP ni d'identifiant de
    /// paiement dans les sorties. Le gel de compte passe par le service de modération (hiérarchie).
    /// </summary>
    [McpServerToolType]
    public sealed class UserTools(
        IMcpCallerAccessor callers,
        McpResponder responder,
        IUserRepository users,
        IModerationService moderation)
    {
        [McpServerTool(Name = "users_list", Title = "List members", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Lists member accounts (id, username, role, verified, sign-up date), optionally filtered by role or a " +
                     "username search. E-mail addresses are never returned.")]
        [McpScope(McpScopes.UsersRead)]
        public async Task<CallToolResult> ListUsers(
            [Description("Username search.")] string? search = null,
            [Description("USER, BANNED, MODDEUR, MODERATEUR, ADMIN or SUPER_ADMIN.")] string? role = null,
            [Description("Page size, 1-100 (default 20).")] int limit = 20,
            [Description("Number of items to skip.")] int offset = 0)
        {
            string? normalizedRole = string.IsNullOrWhiteSpace(role) ? null : role.Trim().ToUpperInvariant();
            if (normalizedRole != null && !Roles.IsValid(normalizedRole))
                return responder.Error("Unknown role.");

            // Recherche sur le pseudo seul : l'outil ne doit pas servir d'oracle d'existence d'e-mail.
            (int l, int o) = McpPaging.Clamp(limit, offset);
            PagedResult<UsersInfo> page = await users.GetAllForAdminAsync(
                new AdminUsersQuery(l, o, search, normalizedRole, null, SearchEmail: false));
            return responder.Data(new
            {
                items = page.Items.Select(u => new { u.Id, u.Username, u.Role, u.IsVerified, u.CreatedAt }).ToList(),
                page.Total,
                page.Limit,
                page.Offset,
            });
        }

        [McpServerTool(Name = "users_set_frozen", Title = "Freeze / unfreeze an account", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
        [Description("Freezes a member account (role becomes BANNED, previous role kept) or restores it. Only accounts " +
                     "strictly below the administrator's rank can be targeted.")]
        [McpScope(McpScopes.UsersModerate)]
        public async Task<CallToolResult> SetFrozen(
            [Description("Member id.")] int userId,
            [Description("true to freeze, false to unfreeze.")] bool frozen,
            [Description("Reason (when freezing).")] string? reason = null)
        {
            McpCaller caller = callers.Caller;
            return responder.FromService(frozen
                ? await moderation.FreezeUser(caller.OwnerId, caller.OwnerRole, userId, reason)
                : await moderation.UnfreezeUser(caller.OwnerId, caller.OwnerRole, userId));
        }
    }
}
