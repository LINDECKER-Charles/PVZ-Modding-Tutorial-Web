
namespace BoilerplateJWT.API_Layer.Dtos.Users
{
    
    public record EmailRequest(
        string Email, 
        string Subject, 
        string Message
    );

    public record EmailContent(
        string Subject,
        string Body
    );
}