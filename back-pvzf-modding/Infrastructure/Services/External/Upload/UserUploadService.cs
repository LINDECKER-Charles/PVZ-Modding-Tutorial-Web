using BoilerplateJWT.Domain.Entities.Users;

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

        public UserUploadService(
            IFileUploadService fileUploadService,
            IImageProcessingService imageProcessingService)
        {
            _fileUploadService = fileUploadService;
            _imageProcessingService = imageProcessingService;
        }

        public async Task<AvatarUploadResult> UpdatePdpAsync(IFormFile file, User user)
        {
            // 1) Nettoyage de l'avatar précédent + ses dérivés AVANT d'écrire le nouveau, pour ne
            // pas laisser d'orphelins. Borné à wwwroot/uploads (cf. DeleteWithDerivativesAsync) :
            // l'éventuel placeholder par défaut (public/assets/...) est ignoré sans risque.
            if (!string.IsNullOrWhiteSpace(user.PdpPath))
                await _fileUploadService.DeleteWithDerivativesAsync(user.PdpPath);

            // 2) Écriture du nouvel original ({userId}_pdp.<ext>) après validation, rangé sous le
            // dossier de l'utilisateur (uploads/users/{userId}/avatar, feature 40).
            string targetFolder = UserUploadPaths.For(user.Id, UploadCategory.Avatar);
            string fileName = ParsePdpFile(file.FileName, user.Id.ToString());
            string originalPath = await _fileUploadService.UploadAsync(
                file, targetFolder, AllowedExtensions, MaxSizeBytes, fileName);

            // 3) Génération des dérivés WebP avatar. Résilient : un échec retombe sur l'original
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

        private static string ParsePdpFile(string fileName, string userId)
        {
            string extension = Path.GetExtension(fileName);
            return $"{userId}_pdp{extension}";
        }
    }
}
