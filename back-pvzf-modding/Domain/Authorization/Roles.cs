using System.Security.Claims;

namespace BoilerplateJWT.Domain.Authorization
{
    public static class Roles
    {
        public const string User = "USER";
        public const string Banned = "BANNED";
        public const string Moddeur = "MODDEUR";
        public const string Moderateur = "MODERATEUR";
        public const string Admin = "ADMIN";
        public const string SuperAdmin = "SUPER_ADMIN";

        /// <summary>Contribution de contenu (tutoriels) : MODDEUR + ADMIN + SUPER_ADMIN.</summary>
        public const string ModdeurPolicy = Moddeur + "," + Admin + "," + SuperAdmin;

        /// <summary>Modération (masquage, gel, file de signalements) : MODERATEUR + ADMIN + SUPER_ADMIN.</summary>
        public const string ModerationPolicy = Moderateur + "," + Admin + "," + SuperAdmin;

        /// <summary>Administration (utilisateurs, stockage, logs) : ADMIN + SUPER_ADMIN.</summary>
        public const string AdminPolicy = Admin + "," + SuperAdmin;

        public static int Rank(string? role) => role switch
        {
            SuperAdmin => 5,
            Admin      => 4,
            Moderateur => 3,
            Moddeur    => 2,
            User       => 1,
            Banned     => 0,
            _          => 1
        };

        public static bool IsValid(string? role) =>
            role is User or Banned or Moddeur or Moderateur or Admin or SuperAdmin;

        /// <summary>
        /// Rôle exposable publiquement (profil public, etc.). Seul MODDEUR est révélé ;
        /// USER/BANNED, MODERATEUR et surtout ADMIN/SUPER_ADMIN sont rabattus sur USER afin
        /// de ne jamais divulguer la hiérarchie privilégiée à des visiteurs anonymes.
        /// </summary>
        public static string PublicRole(string? role) =>
            role == Moddeur ? Moddeur : User;

        /// <summary>
        /// True when <paramref name="actorRole"/> is allowed to perform a
        /// privileged action (delete / ban / mutate) on <paramref name="targetRole"/>.
        /// Rule: the actor must strictly outrank the target. Equal rank is refused,
        /// so an ADMIN cannot act on another ADMIN and a SUPER_ADMIN cannot act on
        /// another SUPER_ADMIN.
        /// </summary>
        public static bool CanActOn(string? actorRole, string? targetRole) =>
            Rank(actorRole) > Rank(targetRole);

        public static string? RoleOf(ClaimsPrincipal principal) =>
            principal.FindFirst(ClaimTypes.Role)?.Value;
    }
}
