using System.Security.Claims;

namespace BoilerplateJWT.Domain.Authorization
{
    /// <summary>
    /// Identité de l'appelant pour les règles de visibilité du contenu (cf.
    /// <see cref="ContentVisibility"/>) : identifiant utilisateur (null = anonyme) + rôle.
    /// Construite par la couche d'entrée (controller HTTP, outil MCP, job…) puis passée
    /// telle quelle aux services applicatifs, qui ne lisent jamais <c>HttpContext</c>
    /// pour décider de la visibilité.
    /// </summary>
    public sealed record ContentViewer(int? UserId, string? Role)
    {
        /// <summary>Visiteur non authentifié : ne voit que le contenu publié.</summary>
        public static readonly ContentViewer Anonymous = new(null, null);

        /// <summary>ADMIN et au-dessus : voient tous les contenus non publiés.</summary>
        public bool IsAdmin => Roles.Rank(Role) >= Roles.Rank(Roles.Admin);

        public static ContentViewer Of(int? userId, string? role) => new(userId, role);

        public static ContentViewer From(ClaimsPrincipal principal) =>
            new(principal.GetUserIdOrNull(), Roles.RoleOf(principal));
    }
}
