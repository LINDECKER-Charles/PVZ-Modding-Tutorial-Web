using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.API_Layer.Dtos.Users
{

    public record EmailRequest(
        [Required, EmailAddress, MaxLength(320)] string Email,
        [Required, MaxLength(255)] string Subject,
        [Required] string Message
    );

    public record EmailContent(
        string Subject,
        string Body
    );
}
