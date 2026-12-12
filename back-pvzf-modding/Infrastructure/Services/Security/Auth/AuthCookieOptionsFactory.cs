using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    /// <summary>
    /// Centralise la construction des <see cref="CookieOptions"/> des cookies
    /// d'auth, dupliquée ~6 fois dans AuthController.
    ///
    /// Sémantique reproduite à l'identique :
    /// <list type="bullet">
    ///   <item><c>HttpOnly = true</c></item>
    ///   <item><c>Secure</c> actif hors développement (cookie envoyé en clair en dev local sur http).</item>
    ///   <item><c>SameSite = Lax</c> en dev, <c>Strict</c> en prod.</item>
    /// </list>
    /// <para>
    /// Les options d'émission et de suppression DOIVENT partager les mêmes
    /// attributs (HttpOnly, Secure, SameSite, Path) — sinon le Set-Cookie de
    /// suppression est traité comme un cookie distinct et l'ancien persiste.
    /// On force donc <c>Path = "/"</c> des deux côtés pour garantir l'appariement.
    /// </para>
    /// </summary>
    public static class AuthCookieOptionsFactory
    {
        /// <summary>
        /// Options pour émettre un cookie d'auth valable <paramref name="lifetime"/>
        /// à partir de maintenant (UTC).
        /// </summary>
        public static CookieOptions BuildAuthCookieOptions(IWebHostEnvironment env, TimeSpan lifetime)
        {
            CookieOptions options = BuildBase(env);
            options.Expires = DateTime.UtcNow.Add(lifetime);
            return options;
        }

        /// <summary>
        /// Options pour supprimer un cookie d'auth. Mêmes attributs que l'émission,
        /// sans date d'expiration future (la suppression est portée par
        /// <see cref="IResponseCookies.Delete(string, CookieOptions)"/>).
        /// </summary>
        public static CookieOptions BuildDeleteCookieOptions(IWebHostEnvironment env) =>
            BuildBase(env);

        /// <summary>Cookies <c>Secure</c> (et donc préfixés <c>__Host-</c>) hors développement.</summary>
        public static bool IsSecure(IHostEnvironment env) => !env.IsDevelopment();

        private static CookieOptions BuildBase(IWebHostEnvironment env) => new()
        {
            HttpOnly = true,
            Secure = IsSecure(env),
            SameSite = env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
            Path = "/"
        };
    }
}
