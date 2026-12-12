namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    /// <summary>
    /// Noms des cookies d'authentification : source unique pour l'émission, la lecture et la
    /// suppression, qui doivent utiliser le même nom (et les mêmes attributs) sous peine de
    /// cookies orphelins côté navigateur.
    /// <para>
    /// Hors développement, les cookies portent le préfixe <c>__Host-</c> : le navigateur ne les
    /// accepte que <c>Secure</c>, sur <c>Path=/</c> et sans <c>Domain</c>, ce qui empêche un
    /// sous-domaine ou une page servie en clair de les poser ou de les écraser (cookie tossing).
    /// En développement local (http), le préfixe est impossible : noms nus.
    /// </para>
    /// </summary>
    public static class AuthCookieNames
    {
        private const string HostPrefix = "__Host-";
        private const string AccessTokenName = "access_token";
        private const string RefreshTokenName = "refresh_token";

        public static string AccessToken(IHostEnvironment env) => Name(env, AccessTokenName);

        public static string RefreshToken(IHostEnvironment env) => Name(env, RefreshTokenName);

        private static string Name(IHostEnvironment env, string name) =>
            AuthCookieOptionsFactory.IsSecure(env) ? HostPrefix + name : name;
    }
}
