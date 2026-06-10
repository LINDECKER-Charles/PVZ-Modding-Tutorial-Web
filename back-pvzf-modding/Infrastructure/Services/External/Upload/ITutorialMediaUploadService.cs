namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Résultat d'un upload de média tuto : URL primaire (WebP pleine taille si la génération a
    /// réussi, sinon l'original en repli) + <c>srcset</c> et dimensions de l'original.
    /// <c>Srcset</c> peut être vide (repli).
    /// </summary>
    public sealed record TutorialMediaUploadResult(string Url, string Srcset, int Width, int Height);

    public interface ITutorialMediaUploadService
    {
        /// <summary>
        /// Stocke une image de média de tutoriel (png/jpeg/webp/gif), génère ses dérivés WebP, et
        /// retourne l'URL primaire (WebP pleine taille) + srcset/dimensions. Le fichier est rangé
        /// sous le dossier de l'auteur (<c>uploads/users/{userId}/lesson</c>, feature 40). Lève
        /// <see cref="ArgumentException"/> si le fichier est invalide (taille/extension/contenu).
        /// La génération de dérivés est résiliente : si elle échoue, l'URL retombe sur l'original.
        /// </summary>
        Task<TutorialMediaUploadResult> UploadAsync(IFormFile file, int userId);
    }
}
