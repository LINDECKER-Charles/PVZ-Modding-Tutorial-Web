using MailKit.Security;

namespace BoilerplateJWT.Infrastructure.Services.External.Email
{
    /// <summary>
    /// Section <c>EmailSettings</c> (variables <c>SMTP_*</c> en conteneur). SMTP facultatif :
    /// <see cref="Host"/> vide = envois désactivés (local, E2E), jamais un échec au démarrage.
    /// </summary>
    public sealed class EmailSettings
    {
        public const string SectionName = "EmailSettings";
        public const int ImplicitTlsPort = 465;
        public const int DefaultTimeoutSeconds = 30;

        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = ImplicitTlsPort;

        /// <summary>
        /// <c>true</c> : TLS implicite sur 465, STARTTLS obligatoire sur tout autre port.
        /// <c>false</c> : STARTTLS obligatoire. Aucun mode ne retombe en clair.
        /// </summary>
        public bool UseSsl { get; set; } = true;

        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;

        /// <summary>Nom affiché de l'expéditeur ; repli sur <c>App:Name</c>.</summary>
        public string FromName { get; set; } = string.Empty;

        /// <summary>
        /// Adresse expéditrice ; repli sur <see cref="Username"/>. Les messageries mutualisées
        /// (Hostinger) refusent ou déclassent un From étranger à la boîte authentifiée.
        /// </summary>
        public string FromAddress { get; set; } = string.Empty;

        /// <summary>Délai maximal d'un envoi complet (connexion, authentification, DATA).</summary>
        public int TimeoutSeconds { get; set; } = DefaultTimeoutSeconds;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);

        public SecureSocketOptions SocketOptions =>
            UseSsl && Port == ImplicitTlsPort ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

        /// <summary>
        /// Complète les valeurs dérivées. Les variables compose absentes arrivent en chaîne vide,
        /// d'où le test <c>IsNullOrWhiteSpace</c> plutôt qu'un simple <c>??</c>.
        /// </summary>
        public void ApplyDefaults(string? appName)
        {
            Host = Host?.Trim() ?? string.Empty;
            Username = Username?.Trim() ?? string.Empty;
            FromAddress = string.IsNullOrWhiteSpace(FromAddress) ? Username : FromAddress.Trim();
            FromName = string.IsNullOrWhiteSpace(FromName) ? appName?.Trim() ?? string.Empty : FromName.Trim();
        }

        /// <summary>
        /// Incohérences d'une configuration renseignée. Messages sans aucune valeur de
        /// configuration : ils partent dans les journaux.
        /// </summary>
        public IReadOnlyList<string> GetConfigurationErrors()
        {
            if (!IsConfigured)
                return [];

            List<string> errors = [];
            if (string.IsNullOrWhiteSpace(Username))
                errors.Add($"{SectionName}:Username manquant");
            if (string.IsNullOrWhiteSpace(Password))
                errors.Add($"{SectionName}:Password manquant");
            if (Port is < 1 or > 65535)
                errors.Add($"{SectionName}:Port hors plage");
            if (Port == ImplicitTlsPort && !UseSsl)
                errors.Add($"{SectionName}:UseSSL doit valoir true sur le port {ImplicitTlsPort} (TLS implicite)");
            if (TimeoutSeconds is < 5 or > 300)
                errors.Add($"{SectionName}:TimeoutSeconds hors plage (5-300)");
            if (!EmailMessageBuilder.IsValidMailbox(FromAddress))
                errors.Add($"{SectionName}:FromAddress invalide");
            return errors;
        }
    }
}
