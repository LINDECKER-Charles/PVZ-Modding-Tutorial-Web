namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    public interface IMailSender
    {
        /// <summary>
        /// Envoie un e-mail. Renvoie <c>false</c> sur tout échec (SMTP non configuré, adresse
        /// rejetée, erreur réseau ou serveur) ; ne lève qu'en cas d'annulation demandée.
        /// </summary>
        Task<bool> SendEmailAsync(OutgoingEmail email, CancellationToken ct = default);

        Task<bool> SendEmailAsync(string to, string subject, string htmlMessage) =>
            SendEmailAsync(new OutgoingEmail(to, subject, htmlMessage));
    }
}
