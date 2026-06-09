using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin
{
    /// <summary>
    /// Accès données EF pour la gestion utilisateur côté admin (lookup par email,
    /// persistance des mutations, suppression), extrait des controllers admin.
    /// Les gardes d'autorisation (rang, anti-escalade) restent dans le controller.
    /// </summary>
    public interface IAdminUserService
    {
        /// <summary>
        /// Charge un utilisateur trackable par email déjà normalisé, ou <c>null</c>.
        /// L'entité est suivie pour permettre une mutation + <see cref="SaveChangesAsync"/>.
        /// </summary>
        Task<User?> FindTrackedByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct = default);

        /// <summary>Persiste les mutations en attente sur le contexte.</summary>
        Task SaveChangesAsync(CancellationToken ct = default);

        /// <summary>Supprime l'utilisateur (cascade ResetToken via FK).</summary>
        Task DeleteAsync(User user, CancellationToken ct = default);

        /// <summary>Indique si un utilisateur d'identifiant <paramref name="userId"/> existe.</summary>
        Task<bool> ExistsAsync(int userId, CancellationToken ct = default);

        /// <summary>
        /// Rôle de l'utilisateur <paramref name="userId"/>, ou <c>null</c> s'il n'existe pas.
        /// Lecture seule (gardes de rang <c>CanActOn</c> côté controller).
        /// </summary>
        Task<string?> GetRoleAsync(int userId, CancellationToken ct = default);

        /// <summary>Identifiants des comptes SUPER_ADMIN (lecture seule, audit log).</summary>
        Task<List<int>> GetSuperAdminIdsAsync(CancellationToken ct = default);
    }
}
