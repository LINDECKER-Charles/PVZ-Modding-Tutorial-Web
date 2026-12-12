using BoilerplateJWT.Domain.Authorization;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin
{
    /// <summary>Périmètre de lecture du journal d'audit pour un lecteur donné.</summary>
    public sealed record AuditLogScope(bool Forbidden, HashSet<int>? ExcludedUserIds);

    /// <summary>
    /// Règle de visibilité du journal d'audit, partagée par l'API d'administration et le serveur MCP :
    /// un non-SUPER_ADMIN ne lit jamais la trace d'un SUPER_ADMIN (filtrée, ou refusée si demandée
    /// explicitement).
    /// </summary>
    public static class AuditLogVisibility
    {
        public static async Task<AuditLogScope> ResolveAsync(
            IAdminUserService adminUsers, string? viewerRole, int? requestedUserId, CancellationToken ct = default)
        {
            if (viewerRole == Roles.SuperAdmin)
                return new AuditLogScope(false, null);

            List<int> superAdminIds = await adminUsers.GetSuperAdminIdsAsync(ct);

            if (requestedUserId.HasValue && superAdminIds.Contains(requestedUserId.Value))
                return new AuditLogScope(true, null);

            return new AuditLogScope(false, superAdminIds.Count > 0 ? superAdminIds.ToHashSet() : null);
        }
    }
}
