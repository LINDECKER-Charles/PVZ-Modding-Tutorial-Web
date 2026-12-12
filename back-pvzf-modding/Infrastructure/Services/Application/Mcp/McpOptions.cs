namespace BoilerplateJWT.Infrastructure.Services.Application.Mcp
{
    /// <summary>
    /// Configuration du serveur MCP (section <c>Mcp</c>, en conteneur : variables <c>Mcp__*</c>).
    /// Tout est borné côté serveur ; les valeurs par défaut sont sûres (serveur coupé).
    /// </summary>
    public sealed class McpOptions
    {
        public const string SectionName = "Mcp";

        /// <summary>Chemin du point d'accès Streamable HTTP (routé vers l'API par nginx via <c>/api/</c>).</summary>
        public const string EndpointPath = "/api/mcp";

        /// <summary>Kill switch : faux ⇒ le point d'accès répond 404 (la gestion des jetons reste disponible).</summary>
        public bool Enabled { get; set; }

        /// <summary>Durée de vie maximale d'un jeton, en jours (l'expiration est obligatoire).</summary>
        public int MaxTokenLifetimeDays { get; set; } = 90;

        /// <summary>Durée proposée par défaut dans l'admin.</summary>
        public int DefaultTokenLifetimeDays { get; set; } = 30;

        /// <summary>Jetons actifs (non révoqués, non expirés) par administrateur.</summary>
        public int MaxActiveTokensPerOwner { get; set; } = 10;

        /// <summary>Requêtes MCP par minute et par jeton (toutes méthodes confondues).</summary>
        public int RequestsPerMinute { get; set; } = 120;

        /// <summary>Appels d'outils d'écriture par minute et par jeton.</summary>
        public int WriteCallsPerMinute { get; set; } = 30;

        /// <summary>Échecs d'authentification tolérés par minute et par IP avant 429.</summary>
        public int AuthFailuresPerMinute { get; set; } = 20;

        /// <summary>Taille maximale d'un corps de requête MCP (base64 d'un média compris).</summary>
        public long MaxRequestBodyBytes { get; set; } = 12 * 1024 * 1024;

        /// <summary>Taille maximale d'un média téléversé via MCP (octets décodés).</summary>
        public long MaxUploadBytes { get; set; } = 8 * 1024 * 1024;

        /// <summary>Taille maximale (caractères) du résultat d'un outil : au-delà, l'appelant doit paginer.</summary>
        public int MaxResultChars { get; set; } = 200_000;

        /// <summary>
        /// Origines navigateur admises (anti DNS-rebinding). Une requête portant un en-tête
        /// <c>Origin</c> absent de cette liste est refusée en 403. Vide par défaut : les clients MCP
        /// natifs n'envoient pas d'<c>Origin</c>.
        /// </summary>
        public string[] AllowedOrigins { get; set; } = [];
    }
}
