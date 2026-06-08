namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    /// <summary>
    /// Noms des cookies d'authentification, aujourd'hui en littéral dans
    /// AuthController. Source unique pour l'émission et la suppression : ces
    /// deux opérations doivent utiliser le même nom (et les mêmes attributs)
    /// sous peine de cookies orphelins côté navigateur.
    /// </summary>
    public static class AuthCookieNames
    {
        public const string AccessToken = "access_token";
        public const string RefreshToken = "refresh_token";
    }
}
