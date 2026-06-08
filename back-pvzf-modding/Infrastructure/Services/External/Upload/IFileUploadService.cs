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
    }
} 