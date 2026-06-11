namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    /// <summary>
    /// Médias des messages privés (photos) : upload sécurisé dans le dossier de l'expéditeur,
    /// résolution disque gatée (appartenance + anti path-traversal) et réécriture des chemins de
    /// stockage relatifs en URL de l'endpoint média gaté. Collaborateur de la façade
    /// <see cref="IMessagingService"/> ; aucune logique conversationnelle ici.
    /// </summary>
    public interface IMessageMediaService
    {
        /// <summary>Taille maximale d'une image de message.</summary>
        const long MaxImageSizeBytes = 10 * 1024 * 1024; // 10 Mo

        /// <summary>
        /// Upload sécurisé (extension + magic-number + MIME) dans le dossier de l'expéditeur,
        /// sous-bucketé par conversation (<c>uploads/users/{senderId}/messages/{conversationId}</c>,
        /// feature 40), HORS arborescence statique. Retourne le chemin de stockage relatif.
        /// Lève <see cref="ArgumentException"/> si le fichier est invalide (format/signature/MIME).
        /// </summary>
        Task<string> UploadAsync(IFormFile file, int senderId, int conversationId);

        /// <summary>
        /// Transforme un chemin de stockage relatif en URL ABSOLUE de l'endpoint média gaté.
        /// Retourne null si l'entrée est vide ou hors d'un dossier de médias de message
        /// (jamais une URL statique exploitable).
        /// </summary>
        string? MediaUrl(string? relativePath);

        /// <summary>
        /// Réécrit chaque URL d'un <c>srcset</c> (entrées <c>url 480w, ...</c>) vers l'endpoint média gaté.
        /// Préserve l'ordre et les descripteurs de largeur. Retourne null si vide.
        /// </summary>
        string? RewriteSrcset(string? srcset);

        /// <summary>
        /// Résout le chemin physique d'une photo de message (schéma par utilisateur, feature 40).
        /// Vérifie que l'acteur ET le propriétaire sont membres de la conversation et neutralise
        /// tout path-traversal. Retourne null si non-membre, nom invalide ou fichier absent.
        /// </summary>
        Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int ownerId, int conversationId, string fileName);

        /// <summary>
        /// Surcharge héritée (pré-migration feature 40) : résout une photo sous
        /// <c>uploads/messages/{conversationId}</c>. Vérifie l'appartenance de l'acteur.
        /// </summary>
        Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int conversationId, string fileName);
    }
}
