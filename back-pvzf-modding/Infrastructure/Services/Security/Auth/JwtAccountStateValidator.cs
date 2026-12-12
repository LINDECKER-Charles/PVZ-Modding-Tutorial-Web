using System.Security.Claims;
using BoilerplateJWT.Domain.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    /// <summary>
    /// Branché sur <see cref="JwtBearerEvents.OnTokenValidated"/> : remplace le rôle signé dans le
    /// jeton par le rôle courant du compte, et refuse un compte supprimé, banni ou gelé. Toute la
    /// chaîne en aval (attributs <c>[Authorize(Roles)]</c>, <see cref="Roles.RoleOf"/>, règles de
    /// visibilité) voit ainsi le rôle réel, et non celui de l'émission du jeton.
    /// </summary>
    public static class JwtAccountStateValidator
    {
        public static async Task ApplyAsync(TokenValidatedContext context)
        {
            if (context.Principal?.Identity is not ClaimsIdentity identity
                || context.Principal.GetUserIdOrNull() is not int userId)
            {
                context.Fail("Jeton sans identité exploitable.");
                return;
            }

            IAccountStateCache accounts = context.HttpContext.RequestServices.GetRequiredService<IAccountStateCache>();
            AccountState? state = await accounts.GetAsync(userId, context.HttpContext.RequestAborted);
            if (state == null || state.IsLockedOut)
            {
                context.Fail("Compte supprimé, banni ou gelé.");
                return;
            }

            foreach (Claim stale in identity.FindAll(c => c.Type == ClaimTypes.Role || c.Type == identity.RoleClaimType).ToList())
                identity.RemoveClaim(stale);
            identity.AddClaim(new Claim(identity.RoleClaimType, state.Role));
        }
    }
}
