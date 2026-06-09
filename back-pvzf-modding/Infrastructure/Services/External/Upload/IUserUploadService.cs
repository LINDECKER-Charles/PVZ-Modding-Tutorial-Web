using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Résultat d'un upload d'avatar : chemin RELATIF (stocké en base, servi via l'endpoint blob
    /// par slug — jamais en statique) du WebP pleine taille, plus les largeurs des variantes
    /// effectivement générées (downscale, jamais d'upscale) et les dimensions de l'original.
    /// <para>
    /// Le front reconstruit le <c>srcset</c> à partir du slug + ces largeurs (l'avatar passe par
    /// l'endpoint blob, pas par un chemin statique) ; on n'expose donc PAS d'URLs absolues ici.
    /// </para>
    /// </summary>
    public sealed record AvatarUploadResult(
        string StoredPath,
        IReadOnlyList<int> VariantWidths,
        int Width,
        int Height);

    public interface IUserUploadService
    {
        /// <summary>
        /// Remplace l'avatar de <paramref name="user"/> : nettoie l'ancien avatar et ses dérivés
        /// WebP, écrit le nouvel original, génère les variantes WebP adaptées aux avatars puis
        /// renvoie le WebP pleine taille (à stocker dans <c>PdpPath</c>) + les largeurs générées.
        /// </summary>
        public Task<AvatarUploadResult> UpdatePdpAsync(IFormFile file, User user);
    }
}
