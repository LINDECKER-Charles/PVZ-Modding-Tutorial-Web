using System.Text.RegularExpressions;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    /// <summary>
    /// Section <c>Backup</c> (variables <c>Backup__*</c>) : archives applicatives chiffrées
    /// (médias, instantanés à la demande) envoyées sur Object Storage, plus la lecture du
    /// journal de la sauvegarde nocturne d'infra-vps. Tout est facultatif : sans bucket, clé ou
    /// destinataire age, l'onglet affiche « non configuré » et rien ne part.
    /// </summary>
    public sealed partial class BackupOptions
    {
        public const string SectionName = "Backup";

        /// <summary>Active la passe nocturne applicative (le déclenchement manuel n'en dépend pas).</summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Préfixe des clés d'objets (<c>prod</c>, <c>local</c>…) : un environnement ne voit ni
        /// n'élague jamais les archives d'un autre.
        /// </summary>
        public string? Environment { get; set; }

        /// <summary>
        /// Destinataire age (clé publique X25519). L'API chiffre seulement : l'identité qui
        /// déchiffre reste hors de l'hôte (coffre), une fuite du serveur ne livre aucune archive.
        /// </summary>
        public string? AgeRecipient { get; set; }

        /// <summary>Heure UTC de la passe nocturne, après celle d'infra-vps (2 h UTC).</summary>
        public int ScheduleHourUtc { get; set; } = 3;

        /// <summary>
        /// Inclure aussi la base dans la passe nocturne. Faux par défaut : la base part déjà
        /// chaque nuit dans le dépôt restic d'infra-vps ; à n'activer que là où il ne la couvre pas.
        /// </summary>
        public bool NightlyDatabase { get; set; }

        /// <summary>Âge au-delà duquel une archive courante est élaguée (marqueur de suppression).</summary>
        public int RetentionDays { get; set; } = 30;

        /// <summary>Âge de la dernière réussite au-delà duquel le panneau signale un retard.</summary>
        public int LateAfterHours { get; set; } = 26;

        /// <summary>Identifiant de la base dans le journal d'infra-vps (colonne <c>base</c>).</summary>
        public string JournalBase { get; set; } = "pvzf";

        public string PgDumpPath { get; set; } = "pg_dump";

        public string AgePath { get; set; } = "age";

        /// <summary>Répertoire des archives en cours d'envoi ; défaut : dossier temporaire du système.</summary>
        public string? WorkDirectory { get; set; }

        public BackupS3Options S3 { get; set; } = new();

        public BackupRoleOptions Role { get; set; } = new();

        /// <summary>Tout ce qu'il faut pour produire et envoyer une archive.</summary>
        public bool IsConfigured =>
            S3.IsConfigured
            && AgeRecipientPattern().IsMatch(AgeRecipient ?? string.Empty)
            && EnvironmentPattern().IsMatch(Environment ?? string.Empty);

        public string ResolveWorkDirectory() =>
            string.IsNullOrWhiteSpace(WorkDirectory)
                ? Path.Combine(Path.GetTempPath(), "pvzf-backups")
                : WorkDirectory;

        [GeneratedRegex("^age1[0-9a-z]{20,}$")]
        private static partial Regex AgeRecipientPattern();

        [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,31}$")]
        private static partial Regex EnvironmentPattern();
    }

    /// <summary>Bucket compatible S3 (Scaleway fr-par) et clé de l'application qui y écrit.</summary>
    public sealed class BackupS3Options
    {
        public string? ServiceUrl { get; set; }

        public string Region { get; set; } = "fr-par";

        public string? Bucket { get; set; }

        public string? AccessKeyId { get; set; }

        public string? SecretAccessKey { get; set; }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(ServiceUrl)
            && !string.IsNullOrWhiteSpace(Bucket)
            && !string.IsNullOrWhiteSpace(AccessKeyId)
            && !string.IsNullOrWhiteSpace(SecretAccessKey);
    }

    /// <summary>
    /// Rôle de lecture d'infra-vps posé par <c>migrate</c> (APPLICATIONS §7). Sans mot de passe,
    /// <c>migrate</c> n'y touche pas : seul le calque prod le fournit.
    /// </summary>
    public sealed class BackupRoleOptions
    {
        public string Name { get; set; } = "pvzf_modding_sauvegarde";

        public string? Password { get; set; }
    }
}
