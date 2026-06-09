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
}
