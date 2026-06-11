using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Http;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Plomberie média PARTAGÉE par l'import d'archive (<see cref="ModuleImportService"/>) et la
    /// duplication (<see cref="ModuleDuplicationService"/>) : écriture physique d'un média via
    /// <see cref="IFileUploadService"/> (+ dérivés WebP best-effort), suppression best-effort pour
    /// le rollback, et réécriture des URLs par nom de fichier (feature 40).
    /// </summary>
    internal sealed class ModuleMediaTransfer
    {
        private readonly IFileUploadService _fileUpload;
        private readonly IImageProcessingService _imageProcessing;

        public ModuleMediaTransfer(IFileUploadService fileUpload, IImageProcessingService imageProcessing)
        {
            _fileUpload = fileUpload;
            _imageProcessing = imageProcessing;
        }

        /// <summary>
        /// Écrit un média (octets bruts) dans le dossier cible via <see cref="IFileUploadService"/>
        /// (validation magic-number réutilisée), régénère ses dérivés WebP (best-effort) et retourne
        /// le chemin SERVI (PrimaryUrl WebP pleine taille, ou repli sur l'original si la conversion a
        /// échoué / cas .gif conservé). Le chemin écrit est ajouté à <paramref name="writtenMedia"/>
        /// pour le rollback best-effort. Partagé par l'import d'archive et le clonage de traduction
        /// (feature 37). Lève <see cref="TransferException"/> si le média est rejeté à la validation.
        /// </summary>
        public async Task<string> CopyMediaBytesAsync(
            byte[] content, string fileName, int actorId, List<string> writtenMedia)
        {
            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            IFormFile form = ModuleArchiveCodec.ToFormFile(content, fileName, ModuleArchiveCodec.MimeFor(ext));

            // Cible disque = dossier leçon de l'auteur de l'import/clone (feature 40).
            string targetFolder = UserUploadPaths.For(actorId, UploadCategory.Lesson);

            string newPath;
            try
            {
                newPath = await _fileUpload.UploadAsync(
                    form, targetFolder, ModuleArchiveCodec.AllowedMediaExtensions, ModuleArchiveCodec.MaxMediaBytes);
            }
            catch (ArgumentException ex)
            {
                // Validation magic-number/MIME a rejeté le média : on échoue net l'opération.
                throw new TransferException($"Média invalide '{fileName}' : {ex.Message}");
            }

            writtenMedia.Add(newPath);

            // Régénère les dérivés WebP pour cohérence (best-effort, non bloquant). Le pipeline
            // supprime l'original brut une fois la pleine taille WebP produite : on doit donc
            // remapper les URLs vers le chemin SERVI (PrimaryUrl = WebP pleine taille, ou repli
            // sur l'original si la conversion a échoué / cas .gif/.webp conservés), jamais vers un
            // original potentiellement supprimé.
            string servedPath = newPath;
            try
            {
                ImageDerivativesResult derivatives =
                    await _imageProcessing.GenerateDerivativesAsync(newPath);
                if (!string.IsNullOrEmpty(derivatives.PrimaryUrl))
                    servedPath = derivatives.PrimaryUrl;
            }
            catch { /* dérivés optionnels : on conserve newPath comme chemin servi */ }

            return servedPath;
        }

        public async Task DeleteMediaBestEffortAsync(IEnumerable<string> paths)
        {
            foreach (string p in paths)
            {
                try { await _fileUpload.DeleteWithDerivativesAsync(p); }
                catch { /* best-effort */ }
            }
        }

        // Réécriture par NOM DE FICHIER (feature 40) : on retrouve chaque référence d'upload
        // embarquée (quel que soit son schéma de dossier) via le scanner, et si son nom de fichier
        // figure dans la table <nom -> chemin servi>, on substitue le chemin complet.
        public static string RewriteMediaUrls(string? value, IReadOnlyDictionary<string, string> fileNameToServed)
        {
            if (string.IsNullOrEmpty(value) || fileNameToServed.Count == 0)
                return value ?? string.Empty;

            string result = value;
            foreach (string reference in UploadReferenceScanner.Scan(value))
            {
                string fileName = Path.GetFileName(reference);
                if (fileNameToServed.TryGetValue(fileName, out string? served)
                    && !string.Equals(reference, served, StringComparison.OrdinalIgnoreCase))
                    result = result.Replace(reference, served, StringComparison.OrdinalIgnoreCase);
            }
            return result;
        }

        public static string? RewriteSingleUrl(string? url, IReadOnlyDictionary<string, string> fileNameToServed)
        {
            if (string.IsNullOrEmpty(url) || fileNameToServed.Count == 0)
                return url;

            // Ne réécrit que les références d'upload auto-hébergées ; les URLs externes https
            // (hôtes autorisés) sont laissées intactes.
            if (!url.Contains("uploads/", StringComparison.OrdinalIgnoreCase))
                return url;

            string fileName = Path.GetFileName(url.Replace('\\', '/'));
            return fileNameToServed.TryGetValue(fileName, out string? served) ? served : url;
        }
    }
}
