using System.Text;
using System.Text.RegularExpressions;
using BoilerplateJWT.Infrastructure.Data.Configurations.Backups;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BoilerplateJWT.Infrastructure.Data.Roles
{
    /// <summary>
    /// Rôle de la sauvegarde nocturne d'infra-vps (APPLICATIONS §7), posé par <c>migrate</c>
    /// après les migrations, dans une transaction, à chaque déploiement : connexion permise,
    /// deux connexions au plus, lecture de toutes les données (<c>pg_read_all_data</c>), INSERT
    /// des neuf colonnes du journal <c>backup_run</c>, rien d'autre. Un conteneur de sauvegarde
    /// compromis lit ce qu'il sauvegarde déjà et ne peut ni modifier ni effacer quoi que ce soit.
    /// </summary>
    /// <remarks>
    /// Jamais dans une migration EF : le mot de passe n'a rien à faire dans l'historique du
    /// schéma. Il n'atteint pas non plus Postgres en clair : seul son vérificateur SCRAM est
    /// envoyé, et seulement s'il a changé. Suppose une connexion superutilisateur (celle du
    /// stack Docker) : lecture de <c>pg_authid</c>, CREATE ROLE, GRANT pg_read_all_data.
    /// </remarks>
    public static partial class BackupRoleProvisioner
    {
        public const string JournalColumns =
            "base, step, started_at, finished_at, succeeded, bytes_read, bytes_added, repository_bytes, detail";

        public static async Task EnsureAsync(
            AppDbContext db,
            BackupRoleOptions role,
            ILogger logger,
            CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(role.Password))
            {
                logger.LogInformation("Rôle de sauvegarde non configuré (Backup:Role:Password absent) : inchangé.");
                return;
            }

            Validate(role);
            string name = role.Name;

            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            List<string> stored = await db.Database
                .SqlQuery<string>($"SELECT COALESCE(rolpassword, '') AS \"Value\" FROM pg_catalog.pg_authid WHERE rolname = {name}")
                .ToListAsync(ct);
            bool exists = stored.Count > 0;
            bool passwordChanged = !exists || !ScramVerifier.Matches(role.Password, stored[0]);

            await db.Database.ExecuteSqlRawAsync(BuildSql(name, exists, passwordChanged ? ScramVerifier.Create(role.Password) : null), ct);
            await transaction.CommitAsync(ct);

            logger.LogInformation(
                "Rôle de sauvegarde {Role} {Action}{Password}.",
                name,
                exists ? "vérifié" : "créé",
                passwordChanged ? ", mot de passe posé" : string.Empty);
        }

        /// <summary>
        /// Refuse ce qui ne peut entrer tel quel dans le SQL (identifiant simple, mot de passe
        /// au format exigé par infra-vps) : une configuration fausse arrête le déploiement.
        /// </summary>
        public static void Validate(BackupRoleOptions role)
        {
            if (!NamePattern().IsMatch(role.Name))
                throw new InvalidOperationException("Backup:Role:Name doit être un identifiant Postgres simple ([a-z_][a-z0-9_]*).");
            if (role.Password == null || !PasswordPattern().IsMatch(role.Password))
                throw new InvalidOperationException("Backup:Role:Password : 16 caractères au moins, lettres, chiffres, - et _.");
        }

        /// <summary>
        /// Le SQL d'un passage. <paramref name="verifier"/> null : mot de passe inchangé. Nom et
        /// vérificateur sont validés avant d'y entrer (aucun paramètre possible dans du DDL).
        /// </summary>
        internal static string BuildSql(string name, bool exists, string? verifier)
        {
            if (!NamePattern().IsMatch(name))
                throw new ArgumentException("Nom de rôle invalide.", nameof(name));
            if (verifier != null && !VerifierPattern().IsMatch(verifier))
                throw new ArgumentException("Vérificateur SCRAM invalide.", nameof(verifier));

            string role = $"\"{name}\"";
            StringBuilder sql = new();
            if (!exists)
                sql.AppendLine($"CREATE ROLE {role};");
            sql.AppendLine(
                $"ALTER ROLE {role} WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS CONNECTION LIMIT 2;");
            if (verifier != null)
                sql.AppendLine($"ALTER ROLE {role} PASSWORD '{verifier}';");

            // Seule appartenance permise : pg_read_all_data ; toute autre, posée à la main, est reprise.
            sql.AppendLine($"""
                DO $memberships$
                DECLARE granted record;
                BEGIN
                    FOR granted IN
                        SELECT m.roleid::regrole AS role, m.grantor::regrole AS grantor
                        FROM pg_catalog.pg_auth_members m
                        WHERE m.member = '{name}'::regrole AND m.roleid <> 'pg_read_all_data'::regrole
                    LOOP
                        EXECUTE format('REVOKE %s FROM %I GRANTED BY %s', granted.role, '{name}', granted.grantor);
                    END LOOP;
                END
                $memberships$;
                """);
            sql.AppendLine($"GRANT pg_read_all_data TO {role};");
            sql.AppendLine($"REVOKE ALL ON public.{BackupRunConfiguration.TableName} FROM {role};");
            sql.AppendLine($"GRANT INSERT ({JournalColumns}) ON public.{BackupRunConfiguration.TableName} TO {role};");
            return sql.ToString();
        }

        [GeneratedRegex("^[a-z_][a-z0-9_]{0,62}$")]
        private static partial Regex NamePattern();

        [GeneratedRegex("^[A-Za-z0-9_-]{16,}$")]
        private static partial Regex PasswordPattern();

        [GeneratedRegex(@"^SCRAM-SHA-256\$\d+:[A-Za-z0-9+/=]+\$[A-Za-z0-9+/=]+:[A-Za-z0-9+/=]+$")]
        private static partial Regex VerifierPattern();
    }
}
