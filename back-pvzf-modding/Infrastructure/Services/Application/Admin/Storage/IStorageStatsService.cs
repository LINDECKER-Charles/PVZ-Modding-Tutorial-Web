using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage
{
    /// <summary>
    /// Calcule l'occupation disque de <c>wwwroot</c> (total, répartition dossier/extension,
    /// top fichiers). Le scan récursif étant I/O-lourd, le résultat est mémoïsé
    /// (<see cref="IMemoryCache"/>) avec un TTL ; <see cref="RecalculateAsync"/> force le refresh.
    /// </summary>
    public interface IStorageStatsService
    {
        /// <summary>Renvoie l'instantané, depuis le cache s'il est encore valide.</summary>
        Task<StorageStats> GetAsync(CancellationToken ct = default);

        /// <summary>Recalcule de force et remplace l'entrée de cache.</summary>
        Task<StorageStats> RecalculateAsync(CancellationToken ct = default);

        /// <summary>
        /// Poids de stockage d'un utilisateur (feature 40) : scanne <c>uploads/users/{userId}/</c>
        /// et renvoie le total + la répartition par catégorie. Retourne null si l'identifiant est
        /// invalide ou si le dossier de l'utilisateur n'existe pas (aucun upload). Non mémoïsé
        /// (scan borné au sous-arbre d'un seul compte).
        /// </summary>
        Task<UserStorageStat?> GetUserStorageAsync(int userId, CancellationToken ct = default);

        /// <summary>
        /// Énumère (récursivement) les fichiers image servis statiquement sous le sous-dossier
        /// <paramref name="folder"/> de <c>wwwroot</c>, triés par date de modification décroissante,
        /// paginés. <paramref name="folder"/> vide = racine de <c>wwwroot</c>. Anti-path-traversal :
        /// retourne null si <paramref name="folder"/> sort de <c>wwwroot</c> (rooted / <c>..</c>).
        /// </summary>
        Task<PagedResult<StorageImageItem>?> ListImagesAsync(
            string? folder, int page, int pageSize, CancellationToken ct = default);

        /// <summary>
        /// Borne de taille (octets) au-delà de laquelle un fichier texte ne doit plus être proposé
        /// en aperçu inline mais seulement en téléchargement (feature 38).
        /// </summary>
        long InlinePreviewMaxBytes { get; }

        /// <summary>
        /// Parcourt un répertoire de <c>wwwroot</c> (explorateur de fichiers, feature 38) :
        /// liste sous-dossiers puis fichiers, triés selon <paramref name="sortBy"/>
        /// (<c>name</c>|<c>size</c>|<c>date</c>, dossiers toujours avant fichiers),
        /// paginés. <paramref name="path"/> vide/null = racine de <c>wwwroot</c>.
        /// Anti-path-traversal : retourne null si <paramref name="path"/> sort de <c>wwwroot</c>
        /// (rooted / <c>..</c> / symlink) ou ne désigne pas un dossier existant.
        /// </summary>
        Task<StorageBrowseResult?> BrowseAsync(
            string? path, string? sortBy, bool desc, int page, int pageSize, CancellationToken ct = default);

        /// <summary>
        /// Résout un chemin relatif à <c>wwwroot</c> vers un FICHIER existant pour téléchargement/aperçu
        /// (feature 38). Valide l'anti-path-traversal (rooted / <c>..</c> / symlink) et l'existence d'un
        /// fichier (pas un dossier), puis renvoie ses métadonnées (chemin absolu, nom, MIME, taille).
        /// Retourne <c>false</c> en cas de chemin invalide, traversal, ou fichier inexistant.
        /// </summary>
        bool TryResolveFile(string? relativePath, out StorageFileResolved resolved);
    }
}
