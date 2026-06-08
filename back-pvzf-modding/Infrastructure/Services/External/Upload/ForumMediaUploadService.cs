namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Upload des images embarquées dans le forum (markdown des topics/commentaires),
    /// réutilisant <see cref="IFileUploadService"/> (validation extension + signature binaire
    /// + MIME). Cible un sous-dossier dédié pour isoler des médias tuto/avatars ; le chemin
    /// retourné est servi statiquement.
    /// </summary>
    public class ForumMediaUploadService : IForumMediaUploadService
    {
        private const string TargetFolder = "uploads/forum-media";
        private const long MaxSizeBytes = 8 * 1024 * 1024; // 8 Mo

        private static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

        private readonly IFileUploadService _fileUploadService;

        public ForumMediaUploadService(IFileUploadService fileUploadService)
        {
            _fileUploadService = fileUploadService;
        }

        public Task<string> UploadAsync(IFormFile file) =>
            _fileUploadService.UploadAsync(file, TargetFolder, AllowedExtensions, MaxSizeBytes);
    }
}
