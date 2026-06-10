namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Conversion centralisée d'un chemin de stockage relatif d'une photo de message vers le
    /// chemin de l'endpoint média GATÉ (jamais une URL statique exploitable). Partagé par
    /// <c>MessagingService</c> et <c>AdminModerationService</c> pour ne pas dupliquer la logique
    /// (feature 40). Gère les DEUX schémas pendant la bascule :
    /// <list type="bullet">
    /// <item>nouveau : <c>uploads/users/{ownerId}/messages/{convId}/{file}</c>
    ///   → <c>api/messages/media/{ownerId}/{convId}/{file}</c></item>
    /// <item>ancien : <c>uploads/messages/{convId}/{file}</c>
    ///   → <c>api/messages/media/{convId}/{file}</c> (endpoint hérité conservé)</item>
    /// </list>
    /// </summary>
    public static class MessageMediaPath
    {
        /// <summary>Racine héritée des médias de message (avant la migration feature 40).</summary>
        public const string LegacyRoot = "uploads/messages";

        /// <summary>
        /// Retourne le chemin de l'endpoint gaté (<c>api/messages/media/...</c>, sans schéma/hôte)
        /// pour un chemin de stockage relatif, ou null si l'entrée est vide ou hors d'un dossier
        /// de médias de message.
        /// </summary>
        public static string? ToGatedUrlPath(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return null;

            string normalized = relativePath.Replace('\\', '/').TrimStart('/');

            // Nouveau schéma : uploads/users/{ownerId}/messages/{convId}/{file...}
            string usersPrefix = UserUploadPaths.Root + "/";
            if (normalized.StartsWith(usersPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string rest = normalized.Substring(usersPrefix.Length);
                string[] parts = rest.Split('/');
                if (parts.Length >= 4
                    && string.Equals(parts[1], "messages", StringComparison.OrdinalIgnoreCase))
                {
                    string owner = parts[0];
                    string conv = parts[2];
                    string file = string.Join('/', parts[3..]);
                    return $"api/messages/media/{owner}/{conv}/{file}";
                }
                return null;
            }

            // Schéma hérité : uploads/messages/{convId}/{file}
            string legacyPrefix = LegacyRoot + "/";
            if (normalized.StartsWith(legacyPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string rest = normalized.Substring(legacyPrefix.Length);
                return $"api/messages/media/{rest}";
            }

            return null;
        }
    }
}
