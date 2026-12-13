namespace BoilerplateJWT.Infrastructure.Services.External.Email.Templates
{
    /// <summary>
    /// Image hébergée par le front sous <c>/assets/email/</c>. Les dimensions sont celles
    /// d'affichage (le PNG est livré en 2x) : elles réservent la place quand le client bloque
    /// les images distantes.
    /// </summary>
    public sealed record EmailImage(string File, int Width, int Height);

    /// <summary>
    /// Images des e-mails. Ces URL sont un contrat permanent : un e-mail déjà délivré les
    /// référence à vie, un fichier ne se renomme ni ne se supprime.
    /// </summary>
    public static class EmailAssets
    {
        public const string Folder = "assets/email";

        public static readonly EmailImage Logo = new("fusion-logo.png", 44, 35);
        public static readonly EmailImage MascotteProtips = new("mascotte-protips.png", 168, 142);
        public static readonly EmailImage MascotteThinking = new("mascotte-thinking.png", 150, 155);
        public static readonly EmailImage MascotteWarning = new("mascotte-warning.png", 120, 165);
        public static readonly EmailImage Sun = new("sun.png", 22, 18);
        public static readonly EmailImage Lock = new("silver-lock.png", 30, 28);
    }

    /// <summary>Bouton d'action, sa durée de validité éventuelle et le lien de secours en clair.</summary>
    public sealed record EmailAction(string Label, string Url, string? Validity, string FallbackHint);

    /// <summary>Ligne libellé / valeur d'un tableau de faits (notification interne).</summary>
    public sealed record EmailFact(string Label, string Value);

    /// <summary>Encadré final (sécurité du compte) précédé d'une icône.</summary>
    public sealed record EmailNotice(EmailImage Icon, string Text);

    public sealed record EmailFooter(string HomeUrl, string Tagline, string Note, string Copyright);

    /// <summary>
    /// Contenu d'un e-mail, en texte brut : <see cref="EmailLayout"/> encode tout ce qu'il
    /// insère dans le HTML et produit la partie texte depuis ce même modèle.
    /// </summary>
    public sealed record EmailView
    {
        public required string Lang { get; init; }
        public required string BaseUrl { get; init; }
        public required string Subject { get; init; }
        /// <summary>Aperçu affiché par la boîte de réception après le sujet.</summary>
        public required string Preheader { get; init; }
        public required string Kicker { get; init; }
        public required string Title { get; init; }
        public required string Lead { get; init; }
        public required EmailImage Art { get; init; }
        public string? Greeting { get; init; }
        public IReadOnlyList<string> Paragraphs { get; init; } = [];
        public IReadOnlyList<EmailFact> Facts { get; init; } = [];
        /// <summary>Texte multiligne cité tel quel (message d'un visiteur).</summary>
        public string? Quote { get; init; }
        public EmailAction? Action { get; init; }
        public EmailNotice? Notice { get; init; }
        public required EmailFooter Footer { get; init; }
    }
}
