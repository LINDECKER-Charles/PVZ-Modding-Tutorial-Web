using BoilerplateJWT.Domain.Entities.Users;
using Microsoft.Extensions.Logging;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Upload des avatars (photos de profil). Réutilise <see cref="IFileUploadService"/> (validation
    /// extension + signature + MIME) puis <see cref="IImageProcessingService"/> pour générer des
    /// dérivés WebP aux tailles d'affichage avatar (cf. <see cref="AvatarWidths"/>). L'avatar n'est
    /// PAS servi en statique : il transite par l'endpoint blob par slug (cf. UserController), c'est
    /// pourquoi on stocke le WebP pleine taille dans <c>PdpPath</c> et on renvoie seulement les
    /// largeurs générées (le srcset slug-based est reconstruit côté front).
    /// </summary>
    public class UserUploadService : IUserUploadService
    {
        private const long MaxSizeBytes = 5 * 1024 * 1024; // 5 Mo
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png" };

        // Tailles d'affichage des avatars (rendu 1x jusqu'au gros profil, marge HiDPI incluse).
        // Volontairement réduit : les avatars sont petits et fréquents (cf. feature 18).
        // Interne (croissant, invariant) : UserController s'en sert pour borner les largeurs `?w=`
        // réellement servies (snapping) — une seule source de vérité pour l'échelle des dérivés.
        internal static readonly int[] AvatarWidths = { 32, 64, 128, 256 };

        private readonly IFileUploadService _fileUploadService;
        private readonly IImageProcessingService _imageProcessingService;
        private readonly ILogger<UserUploadService> _logger;

        public UserUploadService(
            IFileUploadService fileUploadService,
            IImageProcessingService imageProcessingService,
            ILogger<UserUploadService> logger)
        {
            _fileUploadService = fileUploadService;
            _imageProcessingService = imageProcessingService;
            _logger = logger;
        }

        public async Task<AvatarUploadResult> UpdatePdpAsync(IFormFile file, User user)
        {
            // 1) Écriture du nouvel original après validation, rangé sous le dossier de l'utilisateur
            // (uploads/users/{userId}/avatar, feature 40). Nom versionné ({userId}_pdp_{version}.<ext>) :
            // ni l'original ni les dérivés ne recouvrent l'avatar courant, qui reste servi jusqu'à
            // l'enregistrement du nouveau chemin puis est libéré par l'appelant (DeletePdpAsync).
            string targetFolder = UserUploadPaths.For(user.Id, UploadCategory.Avatar);
            string fileName = VersionedPdpName(file.FileName, user.Id);
            string originalPath = await _fileUploadService.UploadAsync(
                file, targetFolder, AllowedExtensions, MaxSizeBytes, fileName);

            // 2) Génération des dérivés WebP avatar. Résilient : un échec retombe sur l'original
            // (PrimaryUrl == original, srcset vide) sans faire échouer l'upload.
            ImageDerivativesResult derivatives =
                await _imageProcessingService.GenerateDerivativesAsync(originalPath, AvatarWidths);

            // Chemin stocké : le WebP pleine taille si la conversion a réussi, sinon l'original.
            string storedPath = derivatives.PrimaryUrl;
            IReadOnlyList<int> generatedWidths = AvatarWidths
                .Where(w => derivatives.Width >= w)
                .ToArray();

            // Pas de variante générée (image plus petite que la plus petite cible, ou repli sur
            // original) => srcset vide côté front.
            if (string.IsNullOrEmpty(derivatives.Srcset))
                generatedWidths = Array.Empty<int>();

            return new AvatarUploadResult(storedPath, generatedWidths, derivatives.Width, derivatives.Height);
        }

        public async Task DeletePdpAsync(string? pdpPath)
        {
            if (string.IsNullOrWhiteSpace(pdpPath))
                return;

            try
            {
                // Borné à wwwroot/uploads (cf. DeleteWithDerivativesAsync) : le placeholder par
                // défaut (public/assets/...) est ignoré sans risque.
                await _fileUploadService.DeleteWithDerivativesAsync(pdpPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Avatar remplacé non supprimé : {Path}", pdpPath);
            }
        }

        private static string VersionedPdpName(string fileName, int userId)
        {
            string extension = Path.GetExtension(fileName).ToLowerInvariant();
            return $"{userId}_pdp_{Guid.NewGuid():N}{extension}";
        }
    }
}
