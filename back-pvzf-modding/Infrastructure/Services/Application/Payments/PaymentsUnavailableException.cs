namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    /// <summary>
    /// Paiements indisponibles faute de configuration Stripe (clé API ou secret webhook vide).
    /// Traduite en 503 par le handler global : un défaut de configuration n'est ni une erreur
    /// du client (400) ni un échec d'authentification (401), et le nom du réglage manquant
    /// n'est jamais renvoyé au client.
    /// </summary>
    public sealed class PaymentsUnavailableException : Exception
    {
        public PaymentsUnavailableException(string missingSetting)
            : base($"Configuration Stripe incomplète : {missingSetting} manquant.")
        {
            MissingSetting = missingSetting;
        }

        public string MissingSetting { get; }
    }
}
