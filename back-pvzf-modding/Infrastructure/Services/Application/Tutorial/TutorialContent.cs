using BoilerplateJWT.Domain.Authorization;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Constantes, gardes de rôle et helpers partagés par les services Tutoriel.
    /// </summary>
    internal static class TutorialContent
    {
        public const int TitleMinLength = 3;
        public const int ModuleTitleMaxLength = 150;
        public const int LessonTitleMaxLength = 160;
        public const int ModuleSummaryMaxLength = 500;
        public const int LessonSummaryMaxLength = 300;
        public const int BodyMaxLength = 80_000;
        public const int WordsPerMinute = 200;

        /// <summary>Bornes de difficulté d'un mini-cours (1 = débutant, 3 = avancé).</summary>
        public const int MinDifficulty = 1;
        public const int MaxDifficulty = 3;

        /// <summary>Nombre maximal de blocs de contenu par mini-cours.</summary>
        public const int MaxBlocksPerLesson = 100;

        /// <summary>Nombre maximal d'images dans un bloc <c>gallery</c>.</summary>
        public const int MaxGalleryImages = 12;

        /// <summary>Longueur max d'une légende / d'un texte alternatif d'image.</summary>
        public const int MediaCaptionMaxLength = 300;
        public const int MediaAltMaxLength = 300;
        public const int CompareLabelMaxLength = 120;

        /// <summary>
        /// Préfixe (chemin relatif au site) HÉRITÉ des médias de tutoriel (pré-migration feature 40).
        /// Toujours accepté en lecture/validation pour les contenus non encore migrés.
        /// </summary>
        public const string MediaUploadPathPrefix = "uploads/lesson-media/";

        /// <summary>
        /// Médias de tutoriel rangés par utilisateur (feature 40) : <c>uploads/users/{id}/lesson/…</c>.
        /// Une URL de média auto-hébergée est acceptée si elle correspond à ce schéma (ou au préfixe
        /// hérité <see cref="MediaUploadPathPrefix"/>).
        /// </summary>
        private static readonly System.Text.RegularExpressions.Regex UserScopedLessonMedia =
            new(@"^/?uploads/users/\d+/lesson/",
                System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>
        /// Hôtes externes autorisés pour les URLs d'images (https obligatoire). Comparaison
        /// insensible à la casse, sous-domaines exclus (correspondance exacte de l'hôte).
        /// </summary>
        public static readonly IReadOnlySet<string> AllowedMediaHosts =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "raw.githubusercontent.com",
                "user-images.githubusercontent.com",
                "i.imgur.com",
                "cdn.discordapp.com",
                "media.discordapp.net"
            };

        /// <summary>
        /// Valide une URL de média : soit un chemin relatif d'upload auto-hébergé
        /// (<see cref="MediaUploadPathPrefix"/>), soit une URL absolue https dont l'hôte
        /// est explicitement autorisé. Toute autre forme est rejetée.
        /// </summary>
        public static bool IsAllowedMediaUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            string trimmed = url.Trim();

            // Un préfixe d'upload ne suffit pas : « uploads/lesson-media/../../x.png » sortirait du
            // dossier une fois combiné au webroot (export, duplication). Aucun segment de remontée
            // ni séparateur Windows n'est admis, quelle que soit la forme de l'URL.
            if (trimmed.Contains("..", StringComparison.Ordinal) || trimmed.Contains('\\'))
                return false;

            if (trimmed.StartsWith(MediaUploadPathPrefix, StringComparison.Ordinal) ||
                trimmed.StartsWith("/" + MediaUploadPathPrefix, StringComparison.Ordinal) ||
                UserScopedLessonMedia.IsMatch(trimmed))
                return true;

            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
                return false;

            return uri.Scheme == Uri.UriSchemeHttps && AllowedMediaHosts.Contains(uri.Host);
        }

        /// <summary>Langage Prism par défaut quand le bloc code n'en précise aucun.</summary>
        public const string DefaultCodeLanguage = "plaintext";

        /// <summary>
        /// Langages autorisés pour un bloc code, alignés sur le set Prism du front.
        /// Comparaison insensible à la casse.
        /// </summary>
        public static readonly IReadOnlySet<string> AllowedCodeLanguages =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "csharp", "cpp", "c", "lua", "python", "javascript", "typescript",
                "json", "markup", "xml", "bash", "glsl", "hlsl", "plaintext"
            };

        /// <summary>
        /// Variantes autorisées pour un bloc callout, alignées sur le set du front.
        /// Comparaison insensible à la casse.
        /// </summary>
        public static readonly IReadOnlySet<string> AllowedCalloutVariants =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "objectives", "prereq", "steps", "tip", "idea", "note",
                "example", "warning", "danger", "lore", "recap"
            };

        /// <summary>Création / édition / réordonnancement / publication : rang ≥ MODDER.</summary>
        public static bool CanContribute(string? role) =>
            Roles.Rank(role) >= Roles.Rank(Roles.Moddeur);

        /// <summary>Suppression : rang ≥ ADMIN.</summary>
        public static bool CanDelete(string? role) =>
            Roles.Rank(role) >= Roles.Rank(Roles.Admin);

        /// <summary>Estimation simple de la durée de lecture (≥ 1 min).</summary>
        public static int EstimateReadingMinutes(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return 1;

            int words = body.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries).Length;

            return Math.Max(1, (int)Math.Ceiling(words / (double)WordsPerMinute));
        }
    }
}
