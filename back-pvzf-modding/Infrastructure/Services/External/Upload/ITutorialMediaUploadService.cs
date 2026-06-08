namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    public interface ITutorialMediaUploadService
    {
        /// <summary>
        /// Stocke une image de média de tutoriel (png/jpeg/webp/gif) et retourne le chemin
        /// relatif au site (même convention que l'upload d'avatar). Lève
        /// <see cref="ArgumentException"/> si le fichier est invalide (taille/extension/contenu).
        /// </summary>
        Task<string> UploadAsync(IFormFile file);
    }
}
