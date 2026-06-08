using System.Security.Claims;

namespace BoilerplateJWT.Domain.Authorization
{
    /// <summary>
    /// Source de vérité unique pour extraire l'identité applicative depuis un
    /// <see cref="ClaimsPrincipal"/>. Le JWT place <c>User.Id</c> (string) dans
    /// <see cref="ClaimTypes.NameIdentifier"/> (cf. JwtService.GenerateToken).
    /// Remplace les méthodes locales dupliquées dans les controllers.
    /// </summary>
    public static class ClaimsPrincipalExtensions
    {
        public static int? GetUserIdOrNull(this ClaimsPrincipal user) =>
            int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

        public static int GetUserId(this ClaimsPrincipal user) =>
            user.GetUserIdOrNull() ?? throw new UnauthorizedAccessException();
    }
}
