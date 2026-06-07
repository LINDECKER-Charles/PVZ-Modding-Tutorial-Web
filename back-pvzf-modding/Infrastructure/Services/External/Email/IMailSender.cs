namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    public interface IMailSender
    {
        Task<bool> SendEmailAsync(string to, string subject, string htmlMessage);
    }
}