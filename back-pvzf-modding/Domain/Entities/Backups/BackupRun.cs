namespace BoilerplateJWT.Domain.Entities.Backups
{
    /// <summary>Étape d'une passe de sauvegarde hors hôte, telle qu'infra-vps l'écrit.</summary>
    public enum BackupStep
    {
        Backup,
        Retention,
        Restore,
        Check
    }

    /// <summary>
    /// Ligne de <c>backup_run</c> : une étape d'une passe de la sauvegarde nocturne d'infra-vps
    /// (pg_dump | restic), consignée par son conteneur à la fin de l'étape, réussie ou non.
    /// </summary>
    /// <remarks>
    /// Contrat : infra-vps <c>docs/APPLICATIONS.md</c> §7. Le conteneur écrit sous le rôle
    /// <c>pvzf_modding_sauvegarde</c>, qui n'a ici que l'INSERT de neuf colonnes (posé par
    /// <c>migrate</c>, cf. BackupRoleProvisioner) ; l'API ne fait que lire. Une étape d'une base
    /// (<see cref="BackupStep.Backup"/>, <see cref="BackupStep.Restore"/>) la nomme, une étape du
    /// dépôt entier (rétention, vérification) n'en nomme aucune.
    /// </remarks>
    public class BackupRun
    {
        /// <summary>Longueur maximale d'un nom de base (identifiant PostgreSQL).</summary>
        public const int DatabaseMaxLength = 63;

        /// <summary>Longueur maximale de la raison ou du résumé d'une étape.</summary>
        public const int DetailMaxLength = 500;

        public long Id { get; set; }

        /// <summary>Base de l'étape telle qu'infra-vps la nomme (<c>pvzf</c>), colonne <c>base</c>.</summary>
        public string? Database { get; set; }

        public BackupStep Step { get; set; }

        public DateTimeOffset StartedAt { get; set; }

        public DateTimeOffset FinishedAt { get; set; }

        public bool Succeeded { get; set; }

        /// <summary>Sauvegarde : taille du dump lu par restic.</summary>
        public long? BytesRead { get; set; }

        /// <summary>Sauvegarde : ce que le dump a ajouté au dépôt, compressé et dédupliqué.</summary>
        public long? BytesAdded { get; set; }

        /// <summary>Rétention : taille du dépôt entier une fois élagué.</summary>
        public long? RepositoryBytes { get; set; }

        /// <summary>Raison d'un échec, ou résumé d'une restauration.</summary>
        public string? Detail { get; set; }

        /// <summary>Arrivée de la ligne en base, posée par le serveur.</summary>
        public DateTimeOffset RecordedAt { get; set; }
    }
}
