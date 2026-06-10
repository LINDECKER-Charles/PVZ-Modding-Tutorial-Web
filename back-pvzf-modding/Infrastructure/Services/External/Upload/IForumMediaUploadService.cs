namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Résultat d'un upload de média forum : URL primaire (WebP pleine taille si la génération a
    /// réussi, sinon l'original en repli) + <c>srcset</c> et dimensions de l'original pour le rendu
    /// responsive. <c>Srcset</c> peut être vide (repli) ; l'appelant doit alors n'utiliser que l'URL.
    /// </summary>
    public sealed record ForumMediaUploadResult(string Url, string Srcset, int Width, int Height);

    public interface IForumMediaUploadService
    {
        /// <summary>
        /// Stocke une image embarquée dans le forum (questions/commentaires, png/jpeg/webp/gif),
        /// génère ses dérivés WebP, et retourne l'URL primaire (WebP pleine taille) + srcset/dimensions.
        /// Le fichier est rangé sous le dossier de l'auteur (<c>uploads/users/{userId}/forum</c>,
        /// feature 40). Lève <see cref="ArgumentException"/> si le fichier est invalide
        /// (taille/extension/contenu). La génération de dérivés est résiliente : si elle échoue,
        /// l'URL retombe sur l'original.
        /// </summary>
        Task<ForumMediaUploadResult> UploadAsync(IFormFile file, int userId);
    }
}
