namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    public interface IFileUploadService
    {
        Task<string> UploadAsync(
            IFormFile file,
            string targetFolder,
            string[] allowedExtensions,
            long maxSizeBytes,
            string? fileName = null
        );

        /// <summary>
        /// Supprime un fichier uploadé désigné par son chemin relatif (ex. <c>uploads/forum-media/x.png</c>).
        /// Garde-fou : le chemin résolu doit rester sous <c>wwwroot/uploads</c>, sinon l'appel est ignoré
        /// (anti path-traversal). Ne lève pas si le fichier est absent. Idempotent.
        /// </summary>
        Task DeleteAsync(string relativePath);

        /// <summary>
        /// Supprime l'original désigné par son chemin relatif ET tous les dérivés WebP générés par
        /// <see cref="IImageProcessingService"/> dans le même dossier (base <c>&lt;guid&gt;.webp</c> et
        /// <c>&lt;guid&gt;.&lt;w&gt;.webp</c>). Mêmes garde-fous que <see cref="DeleteAsync"/>
        /// (anti path-traversal, idempotent, ne lève pas si absent). À utiliser au nettoyage des
        /// orphelins pour ne pas laisser traîner les variantes.
        /// </summary>
        Task DeleteWithDerivativesAsync(string relativePath);

        /// <summary>
        /// Déplace le fichier désigné par <paramref name="sourceRelative"/> ET tous ses fichiers
        /// frères (original brut de même base + dérivés WebP <c>&lt;base&gt;.webp</c> /
        /// <c>&lt;base&gt;.&lt;w&gt;.webp</c>) vers <paramref name="destFolder"/> (dossier relatif),
        /// en conservant les noms de fichiers. Sert au script de migration de l'arborescence par
        /// utilisateur (feature 40).
        /// <para>
        /// Garde-fous : source ET destination doivent rester sous <c>wwwroot/uploads</c> (anti
        /// path-traversal), sinon retourne null. <b>Idempotent</b> : si la source a déjà été
        /// déplacée (fichier source absent mais présent à destination), retourne le nouveau chemin
        /// sans rien faire. Retourne le chemin relatif du fichier à destination, ou null si rien
        /// n'a pu être déplacé/résolu.
        /// </para>
        /// </summary>
        Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder);
    }
} 