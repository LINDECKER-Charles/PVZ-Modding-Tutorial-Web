namespace BoilerplateJWT.Infrastructure.Services.Application.Users
{
    /// <summary>
    /// Issue d'une authentification réussie : jetons à poser en cookies et rôle
    /// renvoyé au client. Le service applicatif ne touche pas à <c>HttpContext</c> ;
    /// le controller mappe ce résultat en cookies + payload HTTP.
    /// </summary>
    public sealed record AuthTokens(int UserId, string Role, string AccessToken, string RefreshToken);

    /// <summary>
    /// Résultat d'une tentative d'authentification. <see cref="Tokens"/> est non null
    /// si et seulement si <see cref="Succeeded"/> est vrai.
    /// </summary>
    public sealed record AuthResult(bool Succeeded, AuthTokens? Tokens, string? ErrorMessage)
    {
        public static AuthResult Ok(AuthTokens tokens) => new(true, tokens, null);
        public static AuthResult Fail(string message) => new(false, null, message);
    }
}
