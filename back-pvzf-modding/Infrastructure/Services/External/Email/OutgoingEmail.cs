using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    /// <summary>
    /// E-mail transactionnel à envoyer. L'expéditeur n'en fait pas partie : il est imposé par
    /// la configuration (boîte authentifiée). Une adresse tierce (visiteur d'un formulaire)
    /// ne peut figurer qu'en <see cref="ReplyTo"/>.
    /// </summary>
    public sealed record OutgoingEmail(string To, string Subject, string HtmlBody, string? ReplyTo = null)
    {
        /// <summary>Partie texte explicite ; absente, elle est dérivée de <see cref="HtmlBody"/>.</summary>
        public string? TextBody { get; init; }

        public static OutgoingEmail For(string to, EmailContent content, string? replyTo = null) =>
            new(to, content.Subject, content.Body, replyTo) { TextBody = content.TextBody };
    }
}
