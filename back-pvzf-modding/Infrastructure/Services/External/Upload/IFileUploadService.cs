namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    public interface IFileUploadService
    {
        Task<string> UploadAsync(
            IFormFile file,
            string targetFolder,
            string[] allowedExtensions,
            long maxSizeBytes,
            string? fileName = null
        );

        /// <summary>
        /// Supprime un fichier uploadé désigné par son chemin relatif (ex. <c>uploads/forum-media/x.png</c>).
        /// Garde-fou : le chemin résolu doit rester sous <c>wwwroot/uploads</c>, sinon l'appel est ignoré
        /// (anti path-traversal). Ne lève pas si le fichier est absent. Idempotent.
        /// </summary>
        Task DeleteAsync(string relativePath);

        /// <summary>
        /// Supprime l'original désigné par son chemin relatif ET tous les dérivés WebP générés par
        /// <see cref="IImageProcessingService"/> dans le même dossier (base <c>&lt;guid&gt;.webp</c> et
        /// <c>&lt;guid&gt;.&lt;w&gt;.webp</c>). Mêmes garde-fous que <see cref="DeleteAsync"/>
        /// (anti path-traversal, idempotent, ne lève pas si absent). À utiliser au nettoyage des
        /// orphelins pour ne pas laisser traîner les variantes.
        /// </summary>
        Task DeleteWithDerivativesAsync(string relativePath);
    }
} 