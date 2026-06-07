using System.Net.Mail;

namespace BoilerplateJWT.Infrastructure.Services.Security.Email
{
    /// <summary>
    /// Normalisation canonique d'un email : Trim + ToLowerInvariant + validation
    /// RFC via System.Net.Mail.MailAddress. Combiné à l'index unique sur User.Email,
    /// empêche les doublons Jean@X.com / jean@x.com / JEAN@X.COM.
    /// </summary>
    public static class EmailNormalizer
    {
        public static string? Normalize(string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return null;
            return email.Trim().ToLowerInvariant();
        }

        public static bool IsValid(string? email)
        {
            string? normalized = Normalize(email);
            if (normalized is null) return false;
            return MailAddress.TryCreate(normalized, out _);
        }
    }
}
