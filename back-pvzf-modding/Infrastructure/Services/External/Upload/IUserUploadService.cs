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
        /// Écrit un nouvel avatar pour <paramref name="user"/> sous un nom versionné, génère ses
        /// variantes WebP puis renvoie le WebP pleine taille (à stocker dans <c>PdpPath</c>) + les
        /// largeurs générées. L'avatar courant n'est pas touché : un fichier refusé
        /// (<see cref="ArgumentException"/>, levée avant toute écriture) le laisse intact. L'appelant
        /// libère l'ancien avec <see cref="DeletePdpAsync"/> une fois le nouveau chemin enregistré.
        /// </summary>
        public Task<AvatarUploadResult> UpdatePdpAsync(IFormFile file, User user);

        /// <summary>
        /// Supprime un avatar et ses dérivés WebP. Sans effet hors de <c>wwwroot/uploads</c>
        /// (placeholder par défaut) ou sur un chemin vide. Best-effort : un échec d'E/S est journalisé,
        /// jamais propagé (l'avatar a déjà été remplacé en base, il ne reste qu'un orphelin).
        /// </summary>
        public Task DeletePdpAsync(string? pdpPath);
    }
}
