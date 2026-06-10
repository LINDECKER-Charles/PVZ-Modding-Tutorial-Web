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
        private const int WebpQuality = 80;

        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ImageProcessingService> _logger;

        public ImageProcessingService(IWebHostEnvironment env, ILogger<ImageProcessingService> logger)
        {
            _env = env;
            _logger = logger;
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

                using Image image = await Image.LoadAsync(originalFullPath);
                int sourceWidth = image.Width;
                int sourceHeight = image.Height;

                var encoder = new WebpEncoder { Quality = WebpQuality };

                // 1) WebP pleine taille (toujours).
                string fullName = FullSizeName(guid);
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

                // Le WebP pleine taille est désormais l'URL primaire servie : l'original brut n'est
                // plus référencé. On le supprime (best-effort) pour ne pas conserver un fichier inutile.
                TryDeleteRedundantOriginal(originalFullPath, Path.Combine(outputDir, fullName));

                return new ImageDerivativesResult(primaryUrl, srcset, sourceWidth, sourceHeight);
            }
            catch (Exception ex)
            {
                // Résilience : un échec de traitement d'image NE DOIT PAS faire échouer l'upload.
                _logger.LogWarning(ex, "Échec de génération des dérivés WebP pour {Path} ; repli sur l'original.",
                    normalizedRelative);
                return Fallback(normalizedRelative);
            }
        }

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
        /// <item><b>GIF</b> : la conversion WebP ci-dessus ne préserve pas l'animation (encodeur
        /// statique) ; on garde le <c>.gif</c> d'origine pour ne pas casser les GIF animés. Choix de lot
        /// (cf. PP2-I1) — à revoir si un encodage WebP animé est introduit.</item>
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
