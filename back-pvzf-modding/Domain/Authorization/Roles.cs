using System.Security.Claims;

namespace BoilerplateJWT.Domain.Authorization
{
    public static class Roles
    {
        public const string User = "USER";
        public const string Banned = "BANNED";
        public const string Modder = "MODDER";
        public const string Admin = "ADMIN";
        public const string SuperAdmin = "SUPER_ADMIN";

        public const string ModderPolicy = Modder + "," + Admin + "," + SuperAdmin;
        public const string AdminPolicy = Admin + "," + SuperAdmin;

        public static int Rank(string? role) => role switch
        {
            SuperAdmin => 4,
            Admin      => 3,
            Modder     => 2,
            User       => 1,
            Banned     => 0,
            _          => 1
        };

        public static bool IsValid(string? role) =>
            role is User or Banned or Modder or Admin or SuperAdmin;

        /// <summary>
        /// Rôle exposable publiquement (profil public, etc.). Seul MODDER est révélé ;
        /// USER/BANNED et surtout ADMIN/SUPER_ADMIN sont rabattus sur USER afin de ne
        /// jamais divulguer la hiérarchie privilégiée à des visiteurs anonymes.
        /// </summary>
        public static string PublicRole(string? role) =>
            role == Modder ? Modder : User;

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
