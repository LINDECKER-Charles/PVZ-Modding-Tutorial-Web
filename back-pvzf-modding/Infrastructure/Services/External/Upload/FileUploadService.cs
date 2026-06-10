using Microsoft.AspNetCore.StaticFiles;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    public class FileUploadService : IFileUploadService
    {
        private readonly IWebHostEnvironment _env;
        private static readonly FileExtensionContentTypeProvider MimeProvider = new();

        // Signatures binaires (magic numbers) par extension. Chaque extension possède une
        // liste d'« alternatives » ; une alternative match si TOUTES ses parties
        // (offset + bytes attendus) matchent simultanément.
        // - PNG : 1 alternative (1 partie)
        // - JPEG : 1 alternative (1 partie, préfixe commun à toutes les variantes)
        // - GIF : 2 alternatives (GIF87a OU GIF89a) — OR entre alternatives
        // - WEBP : 1 alternative à 2 parties (RIFF en 0 ET WEBP en 8) — AND dans l'alternative
        // - PDF : 1 alternative (1 partie)
        private static readonly Dictionary<string, (int Offset, byte[] Bytes)[][]> Signatures = new()
        {
            [".png"] = new[]
            {
                new[] { (0, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) }
            },
            [".jpg"] = new[]
            {
                new[] { (0, new byte[] { 0xFF, 0xD8, 0xFF }) }
            },
            [".jpeg"] = new[]
            {
                new[] { (0, new byte[] { 0xFF, 0xD8, 0xFF }) }
            },
            [".gif"] = new[]
            {
                new[] { (0, new byte[] { 0x47, 0x49, 0x46, 0x38, 0x37, 0x61 }) }, // GIF87a
                new[] { (0, new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }) }  // GIF89a
            },
            [".webp"] = new[]
            {
                new[]
                {
                    (0, new byte[] { 0x52, 0x49, 0x46, 0x46 }),                  // "RIFF"
                    (8, new byte[] { 0x57, 0x45, 0x42, 0x50 })                   // "WEBP"
                }
            },
            [".pdf"] = new[]
            {
                new[] { (0, new byte[] { 0x25, 0x50, 0x44, 0x46 }) }             // %PDF
            },
        };

        // Famille MIME attendue par extension (cross-check vs ContentType fourni par le client
        // et MIME déduit du nom par FileExtensionContentTypeProvider).
        private static readonly Dictionary<string, string[]> AllowedMimes = new()
        {
            [".png"] = new[] { "image/png" },
            [".jpg"] = new[] { "image/jpeg" },
            [".jpeg"] = new[] { "image/jpeg" },
            [".gif"] = new[] { "image/gif" },
            [".webp"] = new[] { "image/webp" },
            [".pdf"] = new[] { "application/pdf" },
        };

        public FileUploadService(IWebHostEnvironment env)
        {
            _env = env;
        }

        public async Task<string> UploadAsync(
            IFormFile file,
            string targetFolder,
            string[] allowedExtensions,
            long maxSizeBytes,
            string? fileName = null
        )
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("Aucun fichier fourni ou fichier vide.");

            if (file.Length > maxSizeBytes)
                throw new ArgumentException(
                    $"Fichier trop volumineux ({FormatMo(file.Length)} Mo). " +
                    $"Taille maximale autorisée : {FormatMo(maxSizeBytes)} Mo.");

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (string.IsNullOrEmpty(extension))
                throw new ArgumentException("Le fichier n'a pas d'extension exploitable.");

            if (!allowedExtensions.Contains(extension))
                throw new ArgumentException(
                    $"Extension « {extension} » non autorisée. " +
                    $"Extensions acceptées : {string.Join(", ", allowedExtensions)}.");

            await ValidateContentAsync(file, extension);

            var uploadsPath = Path.Combine(_env.WebRootPath, targetFolder);
            Directory.CreateDirectory(uploadsPath);

            fileName = fileName ?? $"{Guid.NewGuid()}{extension}";
            var fullPath = Path.Combine(uploadsPath, fileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            return Path.Combine(targetFolder, fileName).Replace("\\", "/");
        }

        public Task DeleteAsync(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return Task.CompletedTask;

            // Normalise les séparateurs et retire un éventuel slash de tête pour rester relatif.
            string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar)
                                             .Replace('\\', Path.DirectorySeparatorChar)
                                             .TrimStart(Path.DirectorySeparatorChar);

            string uploadsRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads"));
            string fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, normalized));

            // Garde-fou anti path-traversal : le chemin résolu DOIT rester sous wwwroot/uploads.
            string rootWithSep = uploadsRoot.EndsWith(Path.DirectorySeparatorChar)
                ? uploadsRoot
                : uploadsRoot + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
                return Task.CompletedTask;

            // Pas d'exception si le fichier est absent (idempotent).
            if (File.Exists(fullPath))
                File.Delete(fullPath);

            return Task.CompletedTask;
        }

        public Task DeleteWithDerivativesAsync(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return Task.CompletedTask;

            string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar)
                                             .Replace('\\', Path.DirectorySeparatorChar)
                                             .TrimStart(Path.DirectorySeparatorChar);

            string uploadsRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads"));
            string fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, normalized));

            // Même garde-fou anti path-traversal que DeleteAsync : tout doit rester sous wwwroot/uploads.
            string rootWithSep = uploadsRoot.EndsWith(Path.DirectorySeparatorChar)
                ? uploadsRoot
                : uploadsRoot + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
                return Task.CompletedTask;

            // 1) Original.
            if (File.Exists(fullPath))
                File.Delete(fullPath);

            // 2) Dérivés WebP du même <guid> : "<guid>.webp" et "<guid>.<w>.webp" dans le même dossier.
            // Le nommage déterministe (cf. ImageProcessingService) permet de tout retrouver via un glob
            // "<guid>.*.webp" + "<guid>.webp", borné au répertoire du fichier (pas de récursion).
            string? directory = Path.GetDirectoryName(fullPath);
            if (directory != null && Directory.Exists(directory))
            {
                string guid = Path.GetFileNameWithoutExtension(fullPath);
                foreach (string derivative in Directory.EnumerateFiles(directory, $"{guid}*.webp"))
                {
                    // Filtre strict : n'accepte que "<guid>.webp" ou "<guid>.<digits>.webp" pour éviter
                    // qu'un autre fichier dont le nom commence par <guid> soit supprimé par erreur.
                    if (IsDerivativeOf(guid, Path.GetFileName(derivative)))
                        File.Delete(derivative);
                }
            }

            return Task.CompletedTask;
        }

        public Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder)
        {
            if (string.IsNullOrWhiteSpace(sourceRelative) || string.IsNullOrWhiteSpace(destFolder))
                return Task.FromResult<string?>(null);

            string fileName = Path.GetFileName(sourceRelative.Replace('\\', '/'));
            if (string.IsNullOrEmpty(fileName))
                return Task.FromResult<string?>(null);

            string uploadsRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads"));
            string rootWithSep = uploadsRoot.EndsWith(Path.DirectorySeparatorChar)
                ? uploadsRoot
                : uploadsRoot + Path.DirectorySeparatorChar;

            string sourceFull = Path.GetFullPath(Path.Combine(_env.WebRootPath, Normalize(sourceRelative)));
            string destDirFull = Path.GetFullPath(Path.Combine(_env.WebRootPath, Normalize(destFolder)));
            string destFileFull = Path.GetFullPath(Path.Combine(destDirFull, fileName));

            // Garde-fou anti path-traversal : source ET destination sous wwwroot/uploads.
            if (!sourceFull.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase) ||
                !destFileFull.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
                return Task.FromResult<string?>(null);

            string newRelative = $"{destFolder.Replace('\\', '/').TrimEnd('/')}/{fileName}";

            // Idempotence : si la source primaire n'existe plus mais que la cible est déjà en place,
            // considérer le déplacement comme déjà effectué (re-exécution sans effet).
            if (!File.Exists(sourceFull))
                return Task.FromResult<string?>(File.Exists(destFileFull) ? newRelative : null);

            Directory.CreateDirectory(destDirFull);

            // Déplace tout le jeu de fichiers partageant la base <stem> (original brut + dérivés WebP).
            // Le filtre « commence par <stem>. » écarte un autre fichier dont le nom ne fait que
            // préfixer la base (ex. "abc" vs "abcd").
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string prefix = stem + ".";
            string? sourceDir = Path.GetDirectoryName(sourceFull);
            if (sourceDir != null && Directory.Exists(sourceDir))
            {
                foreach (string sibling in Directory.EnumerateFiles(sourceDir, stem + "*"))
                {
                    string siblingName = Path.GetFileName(sibling);
                    if (!siblingName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string destSibling = Path.Combine(destDirFull, siblingName);
                    File.Move(sibling, destSibling, overwrite: true);
                }
            }

            return Task.FromResult<string?>(newRelative);
        }

        private static string Normalize(string relativePath) =>
            relativePath.Replace('/', Path.DirectorySeparatorChar)
                        .Replace('\\', Path.DirectorySeparatorChar)
                        .TrimStart(Path.DirectorySeparatorChar);

        /// <summary>Vrai si <paramref name="fileName"/> est un dérivé WebP de <paramref name="guid"/> :
        /// soit <c>&lt;guid&gt;.webp</c>, soit <c>&lt;guid&gt;.&lt;digits&gt;.webp</c>.</summary>
        private static bool IsDerivativeOf(string guid, string fileName)
        {
            if (string.Equals(fileName, $"{guid}.webp", StringComparison.OrdinalIgnoreCase))
                return true;

            string prefix = guid + ".";
            const string suffix = ".webp";
            if (fileName.Length <= prefix.Length + suffix.Length)
                return false;
            if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return false;

            string middle = fileName.Substring(prefix.Length, fileName.Length - prefix.Length - suffix.Length);
            return middle.Length > 0 && middle.All(char.IsDigit);
        }

        private static async Task ValidateContentAsync(IFormFile file, string extension)
        {
            if (!Signatures.TryGetValue(extension, out var alternatives))
                throw new ArgumentException(
                    $"Extension « {extension} » non supportée pour la validation du contenu.");

            // Lit suffisamment d'octets pour couvrir la signature la plus longue.
            int headerLen = alternatives
                .SelectMany(alt => alt)
                .Max(p => p.Offset + p.Bytes.Length);
            byte[] header = new byte[headerLen];

            await using var stream = file.OpenReadStream();
            int read = 0;
            while (read < headerLen)
            {
                int n = await stream.ReadAsync(header.AsMemory(read, headerLen - read));
                if (n == 0) break;
                read += n;
            }

            // Une alternative match si TOUTES ses parties matchent. L'extension match
            // si AU MOINS UNE alternative match (OR entre alternatives).
            bool match = read >= headerLen && alternatives.Any(alt =>
                alt.All(p => MatchesSignature(header, p.Offset, p.Bytes)));
            if (!match)
                throw new ArgumentException(
                    $"Le contenu du fichier ne correspond pas à l'extension « {extension} » " +
                    "(signature binaire invalide). Le fichier est peut-être corrompu ou renommé.");

            // Cross-check MIME : le ContentType annoncé par le client et celui déduit
            // du nom doivent tous deux appartenir à la famille attendue.
            if (!AllowedMimes.TryGetValue(extension, out var allowed))
                throw new ArgumentException(
                    $"Aucun type MIME autorisé n'est défini pour l'extension « {extension} ».");

            if (!string.IsNullOrEmpty(file.ContentType) && !allowed.Contains(file.ContentType))
                throw new ArgumentException(
                    $"Type MIME annoncé « {file.ContentType} » invalide. " +
                    $"Attendu : {string.Join(", ", allowed)}.");

            if (MimeProvider.TryGetContentType(file.FileName, out var inferred)
                && !allowed.Contains(inferred))
                throw new ArgumentException(
                    $"Type MIME déduit du nom « {inferred} » invalide. " +
                    $"Attendu : {string.Join(", ", allowed)}.");
        }

        private static string FormatMo(long bytes) =>
            (bytes / (1024.0 * 1024.0)).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private static bool MatchesSignature(byte[] header, int offset, byte[] bytes)
        {
            if (header.Length < offset + bytes.Length) return false;
            for (int i = 0; i < bytes.Length; i++)
                if (header[offset + i] != bytes[i]) return false;
            return true;
        }
    }
}
