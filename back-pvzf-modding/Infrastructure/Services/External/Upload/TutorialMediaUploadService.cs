namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Upload des médias de mini-cours (images), réutilisant <see cref="IFileUploadService"/>
    /// (validation extension + signature binaire + MIME). Cible un sous-dossier dédié ; après
    /// écriture, délègue à <see cref="IImageProcessingService"/> la génération des dérivés WebP
    /// et renvoie l'URL primaire (WebP pleine taille) + srcset/dimensions servis statiquement.
    /// </summary>
    public class TutorialMediaUploadService : ITutorialMediaUploadService
    {
        // Aligné sur TutorialContent.MediaUploadPathPrefix ("uploads/lesson-media/").
        private const string TargetFolder = "uploads/lesson-media";
        private const long MaxSizeBytes = 8 * 1024 * 1024; // 8 Mo

        private static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

        private readonly IFileUploadService _fileUploadService;
        private readonly IImageProcessingService _imageProcessingService;

        public TutorialMediaUploadService(
            IFileUploadService fileUploadService,
            IImageProcessingService imageProcessingService)
        {
            _fileUploadService = fileUploadService;
            _imageProcessingService = imageProcessingService;
        }

        public async Task<TutorialMediaUploadResult> UploadAsync(IFormFile file)
        {
            string originalPath = await _fileUploadService.UploadAsync(
                file, TargetFolder, AllowedExtensions, MaxSizeBytes);

            ImageDerivativesResult derivatives =
                await _imageProcessingService.GenerateDerivativesAsync(originalPath);

            return new TutorialMediaUploadResult(
                derivatives.PrimaryUrl, derivatives.Srcset, derivatives.Width, derivatives.Height);
        }
    }
}
