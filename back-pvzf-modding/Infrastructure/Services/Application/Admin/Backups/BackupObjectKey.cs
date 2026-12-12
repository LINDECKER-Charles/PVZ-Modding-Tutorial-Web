using System.Globalization;
using System.Text.RegularExpressions;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    /// <summary>Origine d'une archive applicative.</summary>
    public enum BackupTrigger
    {
        Nightly,
        Manual
    }

    /// <summary>Contenu d'une archive applicative.</summary>
    public enum BackupContent
    {
        Database,
        Media
    }

    /// <summary>
    /// Clé d'objet d'une archive : <c>{env}/{aaaa}/{mm}/{aaaammjjThhmmssZ}-{nuit|manuelle}-{base|medias}.{dump|tar.gz}.age</c>.
    /// Lisible dans la console comme dans un <c>aws s3 ls</c>, triable par date, et relue sans
    /// métadonnée : la clé seule dit ce que contient l'objet.
    /// </summary>
    public sealed partial record BackupObjectKey(
        string Environment,
        DateTimeOffset CreatedAt,
        BackupTrigger Trigger,
        BackupContent Content)
    {
        private const string StampFormat = "yyyyMMdd'T'HHmmss'Z'";

        public string Key
        {
            get
            {
                DateTime utc = CreatedAt.UtcDateTime;
                return string.Create(CultureInfo.InvariantCulture,
                    $"{Environment}/{utc:yyyy}/{utc:MM}/{utc.ToString(StampFormat, CultureInfo.InvariantCulture)}"
                    + $"-{TriggerSlug(Trigger)}-{ContentSlug(Content)}{Extension(Content)}");
            }
        }

        /// <summary>Préfixe de toutes les archives d'un environnement.</summary>
        public static string PrefixOf(string environment) => environment + "/";

        public static bool TryParse(string key, out BackupObjectKey parsed)
        {
            parsed = null!;
            Match match = KeyPattern().Match(key);
            if (!match.Success
                || !DateTime.TryParseExact(match.Groups["stamp"].Value, StampFormat, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime stamp))
            {
                return false;
            }

            BackupTrigger trigger = match.Groups["trigger"].Value == "nuit" ? BackupTrigger.Nightly : BackupTrigger.Manual;
            BackupContent content = match.Groups["content"].Value == "base" ? BackupContent.Database : BackupContent.Media;
            if (match.Groups["ext"].Value != Extension(content))
            {
                return false;
            }

            parsed = new BackupObjectKey(
                match.Groups["env"].Value,
                new DateTimeOffset(DateTime.SpecifyKind(stamp, DateTimeKind.Utc)),
                trigger,
                content);
            // Les dossiers aaaa/mm doivent suivre l'horodatage : une clé incohérente n'est pas la nôtre.
            return parsed.Key == key;
        }

        private static string TriggerSlug(BackupTrigger trigger) => trigger switch
        {
            BackupTrigger.Nightly => "nuit",
            BackupTrigger.Manual => "manuelle",
            _ => throw new ArgumentOutOfRangeException(nameof(trigger), trigger, null),
        };

        private static string ContentSlug(BackupContent content) => content switch
        {
            BackupContent.Database => "base",
            BackupContent.Media => "medias",
            _ => throw new ArgumentOutOfRangeException(nameof(content), content, null),
        };

        private static string Extension(BackupContent content) => content switch
        {
            BackupContent.Database => ".dump.age",
            BackupContent.Media => ".tar.gz.age",
            _ => throw new ArgumentOutOfRangeException(nameof(content), content, null),
        };

        [GeneratedRegex(@"^(?<env>[a-z0-9][a-z0-9-]{0,31})/\d{4}/\d{2}/(?<stamp>\d{8}T\d{6}Z)-(?<trigger>nuit|manuelle)-(?<content>base|medias)(?<ext>\.dump\.age|\.tar\.gz\.age)$")]
        private static partial Regex KeyPattern();
    }
}
