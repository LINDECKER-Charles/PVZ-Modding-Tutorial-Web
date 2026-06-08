namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    public interface IForumMediaUploadService
    {
        /// <summary>
        /// Stocke une image embarquée dans le forum (questions/commentaires, png/jpeg/webp/gif)
        /// et retourne le chemin relatif au site (même convention que l'upload de média tuto).
        /// Lève <see cref="ArgumentException"/> si le fichier est invalide (taille/extension/contenu).
        /// </summary>
        Task<string> UploadAsync(IFormFile file);
    }
}
