namespace BoilerplateJWT.API_Layer.Dtos.Admin
{
    /// <summary>
    /// Instantané d'occupation de <c>wwwroot</c> : total, répartition par dossier de
    /// premier niveau et par extension, et top N des plus gros fichiers. Les chemins
    /// exposés sont toujours relatifs à <c>wwwroot</c> (jamais le chemin absolu serveur).
    /// </summary>
    public record StorageStats(
        long TotalBytes,
        int TotalFiles,
        IReadOnlyList<StorageFolderStat> Folders,
        IReadOnlyList<StorageExtensionStat> Extensions,
        IReadOnlyList<StorageFileStat> TopFiles,
        DateTime ComputedAtUtc,
        bool FromCache);

    /// <summary>Agrégat d'un dossier de premier niveau de <c>wwwroot</c> (ex. <c>uploads/forum</c>).</summary>
    public record StorageFolderStat(string Path, long Bytes, int Files);

    /// <summary>
    /// Poids de stockage d'un utilisateur (feature 40) : inventaire de <c>uploads/users/{id}/</c>,
    /// total + répartition par catégorie (<c>avatar</c>/<c>forum</c>/<c>lesson</c>/<c>messages</c>),
    /// pour l'audit d'un compte d'un coup d'œil. <c>Categories[].Path</c> = nom de catégorie.
    /// </summary>
    public record UserStorageStat(
        int UserId,
        long TotalBytes,
        int TotalFiles,
        IReadOnlyList<StorageFolderStat> Categories);

    /// <summary>Agrégat par extension de fichier (sans le point, minuscule ; vide = sans extension).</summary>
    public record StorageExtensionStat(string Extension, long Bytes, int Files);

    /// <summary>Un fichier du top N, chemin relatif à <c>wwwroot</c>.</summary>
    public record StorageFileStat(string Path, long Bytes);

    /// <summary>
    /// Un fichier image énuméré sous <c>wwwroot</c> pour la visualisation admin (feature FIX-4).
    /// <c>RelativePath</c> est relatif à <c>wwwroot</c> (jamais le chemin absolu serveur) ;
    /// <c>Url</c> est le chemin web servi statiquement (slashes normalisés, ex. <c>/uploads/...</c>).
    /// </summary>
    public record StorageImageItem(
        string RelativePath,
        string Url,
        long Bytes,
        DateTime LastModifiedUtc);

    /// <summary>
    /// Une entrée de l'explorateur de fichiers <c>wwwroot</c> (feature 38) : sous-dossier ou
    /// fichier du répertoire courant. <c>RelativePath</c> est relatif à <c>wwwroot</c> (slashes
    /// normalisés, jamais le chemin absolu serveur), utilisable tel quel comme <c>?path=</c>.
    /// <c>Bytes</c> vaut 0 pour les dossiers (taille non agrégée), <c>Ext</c> est null pour les
    /// dossiers (sinon l'extension sans le point, en minuscule ; vide si le fichier n'en a pas).
    /// </summary>
    public record StorageBrowseEntry(
        string Name,
        string RelativePath,
        bool IsDir,
        long Bytes,
        DateTime LastModifiedUtc,
        string? Ext);

    /// <summary>
    /// Un maillon du fil d'Ariane : <c>Name</c> est le libellé affichable (la racine vaut
    /// <c>"wwwroot"</c>), <c>Path</c> est le chemin relatif cumulé à passer à <c>?path=</c>
    /// (vide pour la racine).
    /// </summary>
    public record StorageBreadcrumb(string Name, string Path);

    /// <summary>
    /// Résultat d'un parcours de répertoire de l'explorateur (feature 38). <c>Items</c> est la
    /// page courante (dossiers triés avant fichiers) ; <c>TotalCount</c> est le nombre total
    /// d'entrées du répertoire avant pagination ; <c>CurrentPath</c> est le chemin relatif normalisé
    /// du dossier listé (vide = racine) ; <c>Breadcrumbs</c> décrit le chemin de la racine au dossier courant.
    /// </summary>
    public record StorageBrowseResult(
        IReadOnlyList<StorageBrowseEntry> Items,
        int TotalCount,
        string CurrentPath,
        IReadOnlyList<StorageBreadcrumb> Breadcrumbs);

    /// <summary>
    /// Métadonnées d'un fichier résolu pour téléchargement/aperçu (feature 38) :
    /// <c>FullPath</c> est le chemin absolu serveur (jamais exposé au client), <c>FileName</c>
    /// le nom à présenter, <c>ContentType</c> le MIME déduit (fallback <c>application/octet-stream</c>),
    /// <c>Bytes</c> la taille. Sert à décider streaming inline vs attachment côté controller.
    /// </summary>
    public record StorageFileResolved(
        string FullPath,
        string FileName,
        string ContentType,
        long Bytes);
}
