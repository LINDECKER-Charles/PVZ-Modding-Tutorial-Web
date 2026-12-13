using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Génération synchrone (à l'upload) de dérivés WebP via SixLabors.ImageSharp. WebP est rapide
    /// à encoder ; pas de file d'attente. La logique de nommage/srcset (pure) est isolée en méthodes
    /// statiques internes pour être testable sans I/O.
    /// </summary>
    public class ImageProcessingService : IImageProcessingService
    {
        // Largeurs cibles du srcset. On ne génère une variante que si la largeur SOURCE est >= cible
        // (jamais d'upscale). Le WebP pleine taille est toujours produit en plus.
        private static readonly int[] TargetWidths = { 480, 960, 1440 };

        // Qualité WebP (lossy). 80 = bon compromis poids/qualité pour des captures/illustrations.
        private const int WebpQuality = ImageMetadataScrubber.WebpQuality;

        // Verrous de génération à la demande, par chemin de dérivé : deux requêtes concurrentes sur
        // le même dérivé n'encodent qu'une fois (la seconde réutilise le fichier après le verrou).
        // Statique car le service est scoped alors que le disque est partagé entre requêtes. Borne
        // naturelle : un dérivé distinct par (avatar, largeur servie) — pas d'éviction nécessaire.
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> VariantLocks =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ImageProcessingService> _logger;
        private readonly ImageDecodeGuard _decodeGuard;

        // L'en-tête est lu d'abord (Identify, sans décodage) et l'image refusée au-delà du budget de
        // la garde, avant toute allocation ; le décodage lui-même attend un créneau de la garde.
        public ImageProcessingService(
            IWebHostEnvironment env, ILogger<ImageProcessingService> logger, ImageDecodeGuard decodeGuard)
        {
            _env = env;
            _logger = logger;
            _decodeGuard = decodeGuard;
        }

        public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath) =>
            GenerateDerivativesAsync(relativeOriginalPath, TargetWidths);

        public async Task<ImageDerivativesResult> GenerateDerivativesAsync(
            string relativeOriginalPath,
            IReadOnlyCollection<int> targetWidths)
        {
            // Fallback en cas d'entrée vide : l'original (ici inconnu) reste la seule URL.
            if (string.IsNullOrWhiteSpace(relativeOriginalPath))
                return new ImageDerivativesResult(relativeOriginalPath, string.Empty, 0, 0);

            // Largeurs dédupliquées + triées croissantes ; on ignore les valeurs non positives.
            int[] widths = (targetWidths ?? Array.Empty<int>())
                .Where(w => w > 0)
                .Distinct()
                .OrderBy(w => w)
                .ToArray();

            string normalizedRelative = relativeOriginalPath.Replace('\\', '/').TrimStart('/');

            try
            {
                string originalFullPath = Path.GetFullPath(
                    Path.Combine(_env.WebRootPath, normalizedRelative.Replace('/', Path.DirectorySeparatorChar)));

                if (!File.Exists(originalFullPath))
                {
                    _logger.LogWarning("Image introuvable pour génération de dérivés : {Path}", normalizedRelative);
                    return Fallback(normalizedRelative);
                }

                string directoryRelative = GetDirectory(normalizedRelative);
                string guid = Path.GetFileNameWithoutExtension(normalizedRelative);
                string outputDir = Path.GetDirectoryName(originalFullPath)!;

                ImageInfo info = await Image.IdentifyAsync(originalFullPath);
                EnsureWithinDecodeBudget(info);

                // Image animée (GIF, WebP…) : l'encodeur WebP est statique, pleine taille et variantes
                // n'en garderaient que la première image. Servie telle qu'envoyée, sans srcset.
                if (info.FrameMetadataCollection.Count > 1)
                    return new ImageDerivativesResult(normalizedRelative, string.Empty, info.Width, info.Height);

                string fullName = FullSizeName(guid);
                ImageDerivativesResult result = await _decodeGuard.RunAsync(async () =>
                {
                    using Image image = await Image.LoadAsync(originalFullPath);
                    // Avant lecture des dimensions : l'orientation EXIF peut permuter largeur et hauteur.
                    ImageMetadataScrubber.Scrub(image);
                    int sourceWidth = image.Width;
                    int sourceHeight = image.Height;

                    var encoder = new WebpEncoder { Quality = WebpQuality };

                    // 1) WebP pleine taille (toujours).
                    await EncodeIfAbsentAsync(image, Path.Combine(outputDir, fullName), encoder, targetWidth: null);

                    // 2) Variantes downscale (uniquement si la source est assez large — jamais d'upscale).
                    var variants = new List<(int Width, string FileName)>();
                    foreach (int width in widths)
                    {
                        if (sourceWidth < width)
                            continue;

                        string variantName = VariantName(guid, width);
                        await EncodeIfAbsentAsync(image, Path.Combine(outputDir, variantName), encoder, width);
                        variants.Add((width, variantName));
                    }

                    string primaryUrl = CombineUrl(directoryRelative, fullName);
                    string srcset = BuildSrcset(directoryRelative, variants, fullName, sourceWidth);
                    return new ImageDerivativesResult(primaryUrl, srcset, sourceWidth, sourceHeight);
                });

                // Le WebP pleine taille est désormais l'URL primaire servie : l'original brut n'est
                // plus référencé. On le supprime (best-effort) pour ne pas conserver un fichier inutile.
                TryDeleteRedundantOriginal(originalFullPath, Path.Combine(outputDir, fullName));

                return result;
            }
            catch (Exception ex)
            {
                // Résilience : un échec de traitement d'image NE DOIT PAS faire échouer l'upload.
                _logger.LogWarning(ex, "Échec de génération des dérivés WebP pour {Path} ; repli sur l'original.",
                    normalizedRelative);
                return Fallback(normalizedRelative);
            }
        }

        public async Task<string?> GetOrCreateVariantAsync(string relativeOriginalPath, int maxDimension)
        {
            if (string.IsNullOrWhiteSpace(relativeOriginalPath) || maxDimension <= 0)
                return null;

            string normalized = relativeOriginalPath.Replace('\\', '/').TrimStart('/');

            string webRoot = Path.GetFullPath(_env.WebRootPath);
            string rootWithSep = webRoot.EndsWith(Path.DirectorySeparatorChar)
                ? webRoot
                : webRoot + Path.DirectorySeparatorChar;
            string originalFull = Path.GetFullPath(
                Path.Combine(webRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));

            // Garde-fou anti path-traversal : le chemin stocké en base est réputé sûr, mais on
            // refuse par principe toute résolution hors de wwwroot (même pattern que FileUploadService).
            if (!originalFull.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
                return null;

            if (!File.Exists(originalFull))
                return null;

            string baseName = Path.GetFileNameWithoutExtension(normalized);
            string variantName = VariantName(baseName, maxDimension);
            string variantFull = Path.Combine(Path.GetDirectoryName(originalFull)!, variantName);
            string variantRelative = CombineUrl(GetDirectory(normalized), variantName);

            // Cache disque (lecture optimiste hors verrou) : dérivé présent et au moins aussi
            // récent que l'original — cas nominal, aucun coût d'encodage.
            if (IsUpToDate(variantFull, originalFull))
                return variantRelative;

            SemaphoreSlim gate = VariantLocks.GetOrAdd(variantFull, static _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync();
            try
            {
                // Double-check après acquisition : une requête concurrente a pu générer le dérivé.
                if (IsUpToDate(variantFull, originalFull))
                    return variantRelative;

                // Identify (en-tête seul, pas de décodage complet) jette sur un fichier corrompu
                // ou illisible -> catch global, repli null.
                ImageInfo info = await Image.IdentifyAsync(originalFull);
                EnsureWithinDecodeBudget(info);
                bool fitsTarget = Math.Max(info.Width, info.Height) <= maxDimension;

                // Jamais d'upscale : un WebP qui tient déjà dans la cible est servi tel quel
                // (le ré-encoder n'apporterait rien — et on évite ainsi un décodage par requête).
                // Un original non-WebP est transcodé même sans redimensionnement (gain de poids
                // + format homogène).
                if (fitsTarget && normalized.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
                    return normalized;

                await _decodeGuard.RunAsync(async () =>
                {
                    using Image image = await Image.LoadAsync(originalFull);
                    ImageMetadataScrubber.Scrub(image);

                    if (!fitsTarget)
                    {
                        image.Mutate(ctx => ctx.Resize(new ResizeOptions
                        {
                            Size = new Size(maxDimension, maxDimension), // côté long borné, ratio préservé
                            Mode = ResizeMode.Max
                        }));
                    }

                    // Écriture atomique : encodage vers un fichier temporaire puis move avec overwrite.
                    // Un lecteur concurrent ne voit jamais un dérivé partiellement écrit.
                    string temp = $"{variantFull}.{Guid.NewGuid():N}.tmp";
                    try
                    {
                        await image.SaveAsWebpAsync(temp, new WebpEncoder { Quality = WebpQuality });
                        File.Move(temp, variantFull, overwrite: true);
                    }
                    finally
                    {
                        // Nettoyage best-effort du temporaire si l'encodage ou le move a échoué.
                        if (File.Exists(temp))
                        {
                            try { File.Delete(temp); } catch { /* best-effort */ }
                        }
                    }
                });

                return variantRelative;
            }
            catch (Exception ex)
            {
                // Résilience : tout échec (original corrompu, I/O) logge et retombe sur null ;
                // l'appelant sert alors l'original plutôt que d'échouer la requête.
                _logger.LogWarning(ex,
                    "Échec de génération à la demande du dérivé {Dimension}px pour {Path} ; repli sur l'original.",
                    maxDimension, normalized);
                return null;
            }
            finally
            {
                gate.Release();
            }
        }

        /// <summary>Lève si l'image décodée dépasserait le budget mémoire de <see cref="ImageDecodeGuard"/>.</summary>
        private void EnsureWithinDecodeBudget(ImageInfo info)
        {
            if (!_decodeGuard.Fits(info))
                throw new InvalidDataException(
                    $"Image trop grande pour être décodée : {info.Width}×{info.Height} px, " +
                    $"{Math.Max(1, info.FrameMetadataCollection.Count)} image(s).");
        }

        /// <summary>Vrai si le dérivé existe et est au moins aussi récent que l'original
        /// (régénération requise quand l'original a été remplacé après coup).</summary>
        private static bool IsUpToDate(string variantFull, string originalFull) =>
            File.Exists(variantFull) &&
            File.GetLastWriteTimeUtc(variantFull) >= File.GetLastWriteTimeUtc(originalFull);

        private static ImageDerivativesResult Fallback(string relativeOriginalPath) =>
            new(relativeOriginalPath, string.Empty, 0, 0);

        /// <summary>
        /// Supprime l'original brut une fois les dérivés générés, dès lors qu'il est devenu redondant.
        /// Appelée UNIQUEMENT depuis le chemin de succès, après production du WebP pleine taille — en
        /// cas d'échec/repli, on ne passe jamais ici et l'original est donc conservé (résilience).
        /// <para>Cas explicitement préservés (on NE supprime PAS) :</para>
        /// <list type="bullet">
        /// <item><b>Original déjà WebP</b> : l'upload EST le format cible. Comme <see cref="FullSizeName"/>
        /// réutilise le même <c>&lt;guid&gt;.webp</c>, l'original et la pleine taille sont le même fichier ;
        /// le supprimer reviendrait à effacer l'image servie.</item>
        /// <item><b>GIF</b> : le <c>.gif</c> d'origine est conservé (choix de lot, cf. PP2-I1). Un GIF
        /// animé n'arrive pas jusqu'ici : il est servi tel qu'envoyé, sans dérivé (encodeur WebP
        /// statique).</item>
        /// </list>
        /// <para>Best-effort : tout échec de suppression est loggé et avalé — il ne doit jamais faire
        /// échouer l'upload. Idempotent : l'absence de l'original (génération rejouée à l'import) n'est
        /// pas une erreur.</para>
        /// </summary>
        private void TryDeleteRedundantOriginal(string originalFullPath, string fullSizeWebpFullPath)
        {
            string extension = Path.GetExtension(originalFullPath);

            // Original déjà au format cible (.webp) : ne pas supprimer la pleine taille servie.
            if (string.Equals(extension, ".webp", StringComparison.OrdinalIgnoreCase))
                return;

            // GIF : conserver l'original pour préserver une éventuelle animation (cf. doc ci-dessus).
            if (string.Equals(extension, ".gif", StringComparison.OrdinalIgnoreCase))
                return;

            // Garde-fou : ne supprimer l'original que si le WebP pleine taille existe réellement sur
            // disque (jamais se retrouver sans aucune image). Chemins distincts par construction ici.
            if (!File.Exists(fullSizeWebpFullPath))
                return;

            try
            {
                // Idempotent : pas d'erreur si l'original a déjà été supprimé (rejouage à l'import).
                if (File.Exists(originalFullPath))
                    File.Delete(originalFullPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Échec de suppression de l'original brut après génération des dérivés : {Path}",
                    originalFullPath);
            }
        }

        /// <summary>Encode <paramref name="source"/> en WebP vers <paramref name="fullPath"/> si absent
        /// (idempotence). <paramref name="targetWidth"/> non-null déclenche un redimensionnement (ratio
        /// préservé) sur une copie ; null encode l'image telle quelle (pleine taille).</summary>
        private static async Task EncodeIfAbsentAsync(Image source, string fullPath, WebpEncoder encoder, int? targetWidth)
        {
            if (File.Exists(fullPath))
                return;

            if (targetWidth is { } width)
            {
                using Image resized = source.Clone(ctx => ctx.Resize(new ResizeOptions
                {
                    Size = new Size(width, 0), // hauteur 0 = calcul auto, ratio préservé
                    Mode = ResizeMode.Max
                }));
                await resized.SaveAsWebpAsync(fullPath, encoder);
            }
            else
            {
                await source.SaveAsWebpAsync(fullPath, encoder);
            }
        }

        // --- Logique de nommage / srcset (pure, testable en isolation) ---

        /// <summary>Nom du WebP pleine taille : <c>&lt;guid&gt;.webp</c>.</summary>
        internal static string FullSizeName(string guid) => $"{guid}.webp";

        /// <summary>Nom d'une variante de largeur : <c>&lt;guid&gt;.&lt;w&gt;.webp</c>.</summary>
        internal static string VariantName(string guid, int width) => $"{guid}.{width}.webp";

        /// <summary>
        /// Construit la valeur de l'attribut <c>srcset</c> : variantes triées par largeur croissante
        /// puis le WebP pleine taille avec la largeur source. Format : <c>url 480w, url 960w, ... urlfull &lt;w&gt;w</c>.
        /// </summary>
        internal static string BuildSrcset(
            string directoryRelative,
            IReadOnlyList<(int Width, string FileName)> variants,
            string fullSizeName,
            int sourceWidth)
        {
            var sb = new StringBuilder();
            foreach (var (width, fileName) in variants.OrderBy(v => v.Width))
            {
                AppendEntry(sb, CombineUrl(directoryRelative, fileName), width);
            }
            AppendEntry(sb, CombineUrl(directoryRelative, fullSizeName), sourceWidth);
            return sb.ToString();
        }

        private static void AppendEntry(StringBuilder sb, string url, int width)
        {
            if (sb.Length > 0)
                sb.Append(", ");
            sb.Append(url).Append(' ').Append(width.ToString(CultureInfo.InvariantCulture)).Append('w');
        }

        /// <summary>Répertoire relatif (au format URL, sans slash final) d'un chemin <c>a/b/c.ext</c>.</summary>
        internal static string GetDirectory(string relativePath)
        {
            int slash = relativePath.LastIndexOf('/');
            return slash < 0 ? string.Empty : relativePath[..slash];
        }

        private static string CombineUrl(string directoryRelative, string fileName) =>
            string.IsNullOrEmpty(directoryRelative) ? fileName : $"{directoryRelative}/{fileName}";
    }
}
