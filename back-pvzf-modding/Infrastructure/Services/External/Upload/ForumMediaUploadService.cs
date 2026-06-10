namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Upload des images embarquées dans le forum (markdown des topics/commentaires),
    /// réutilisant <see cref="IFileUploadService"/> (validation extension + signature binaire
    /// + MIME). Cible un sous-dossier dédié pour isoler des médias tuto/avatars ; après écriture,
    /// délègue à <see cref="IImageProcessingService"/> la génération des dérivés WebP et renvoie
    /// l'URL primaire (WebP pleine taille) + srcset/dimensions servis statiquement.
    /// </summary>
    public class ForumMediaUploadService : IForumMediaUploadService
    {
        private const long MaxSizeBytes = 8 * 1024 * 1024; // 8 Mo

        private static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

        private readonly IFileUploadService _fileUploadService;
        private readonly IImageProcessingService _imageProcessingService;

        public ForumMediaUploadService(
            IFileUploadService fileUploadService,
            IImageProcessingService imageProcessingService)
        {
            _fileUploadService = fileUploadService;
            _imageProcessingService = imageProcessingService;
        }

        public async Task<ForumMediaUploadResult> UploadAsync(IFormFile file, int userId)
        {
            string targetFolder = UserUploadPaths.For(userId, UploadCategory.Forum);
            string originalPath = await _fileUploadService.UploadAsync(
                file, targetFolder, AllowedExtensions, MaxSizeBytes);

            ImageDerivativesResult derivatives =
                await _imageProcessingService.GenerateDerivativesAsync(originalPath);

            return new ForumMediaUploadResult(
                derivatives.PrimaryUrl, derivatives.Srcset, derivatives.Width, derivatives.Height);
        }
    }
}
