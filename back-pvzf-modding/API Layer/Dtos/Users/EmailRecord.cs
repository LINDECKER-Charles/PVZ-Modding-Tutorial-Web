using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.API_Layer.Dtos.Users
{

    public record EmailRequest(
        [Required, EmailAddress, MaxLength(320)] string Email,
        [Required, MaxLength(255)] string Subject,
        [Required] string Message
    );

    /// <summary>
    /// E-mail rendu : sujet, corps HTML et alternative texte explicite (à défaut, l'envoi la
    /// dérive du HTML).
    /// </summary>
    public record EmailContent(
        string Subject,
        string Body,
        string? TextBody = null
    );
}
