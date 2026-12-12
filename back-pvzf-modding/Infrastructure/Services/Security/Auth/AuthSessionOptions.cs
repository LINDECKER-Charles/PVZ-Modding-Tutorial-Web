namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    /// <summary>Durées de vie des sessions (section <c>Auth</c>).</summary>
    public sealed class AuthSessionOptions
    {
        public const string SectionName = "Auth";

        /// <summary>Validité d'un refresh token, renouvelée à chaque rotation.</summary>
        public static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

        /// <summary>
        /// Durée de vie absolue d'une session, comptée depuis la connexion : la rotation du
        /// refresh token ne la prolonge pas. Au-delà, l'utilisateur se reconnecte.
        /// </summary>
        public int SessionMaxAgeDays { get; set; } = 30;

        public TimeSpan SessionMaxAge => TimeSpan.FromDays(SessionMaxAgeDays);
    }
}
