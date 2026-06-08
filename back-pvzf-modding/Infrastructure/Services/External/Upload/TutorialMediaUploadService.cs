namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Upload des médias de mini-cours (images), réutilisant <see cref="IFileUploadService"/>
    /// (validation extension + signature binaire + MIME). Cible un sous-dossier dédié pour
    /// ne pas interférer avec les avatars ; le chemin retourné est servi statiquement.
    /// </summary>
    public class TutorialMediaUploadService : ITutorialMediaUploadService
    {
        // Aligné sur TutorialContent.MediaUploadPathPrefix ("uploads/lesson-media/").
        private const string TargetFolder = "uploads/lesson-media";
        private const long MaxSizeBytes = 8 * 1024 * 1024; // 8 Mo

        private static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

        private readonly IFileUploadService _fileUploadService;

        public TutorialMediaUploadService(IFileUploadService fileUploadService)
        {
            _fileUploadService = fileUploadService;
        }

        public Task<string> UploadAsync(IFormFile file) =>
            _fileUploadService.UploadAsync(file, TargetFolder, AllowedExtensions, MaxSizeBytes);
    }
}
