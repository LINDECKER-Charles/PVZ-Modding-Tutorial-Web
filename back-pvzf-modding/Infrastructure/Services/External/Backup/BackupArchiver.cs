using System.Globalization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Npgsql;

namespace BoilerplateJWT.Infrastructure.Services.External.Backup
{
    /// <summary>
    /// Archives chiffrées côté client avec age (destinataire public seul) : <c>pg_dump -Fc</c>
    /// pour la base, tar.gz pour les médias. Le clair ne touche jamais le disque : il passe du
    /// producteur à l'entrée de <c>age</c>, dont seule la sortie chiffrée est écrite.
    /// </summary>
    public sealed class BackupArchiver : IBackupArchiver
    {
        private const int BufferSize = 81920;
        private static readonly TimeSpan ToolExitGrace = TimeSpan.FromSeconds(5);

        private readonly BackupOptions _options;
        private readonly string? _connectionString;
        private readonly string _uploadsRoot;

        public BackupArchiver(IOptions<BackupOptions> options, IConfiguration configuration, IWebHostEnvironment environment)
        {
            _options = options.Value;
            _connectionString = configuration.GetConnectionString("DefaultConnection");
            string webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
            _uploadsRoot = Path.Combine(webRoot, MediaArchiveWriter.EntryRoot);
        }

        public async Task<BackupArchiveStats> CreateAsync(BackupContent content, string destinationPath, CancellationToken ct)
        {
            string recipient = _options.AgeRecipient
                ?? throw new BackupException("Destinataire age non configuré.");

            await using ExternalProcess age = ExternalProcess.Start(
                _options.AgePath, ["--encrypt", "--recipient", recipient], redirectInput: true);
            await using FileStream file = new(
                destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);

            Task pump = age.Output.CopyToAsync(file, BufferSize, ct);
            BackupArchiveStats stats;
            try
            {
                stats = content switch
                {
                    BackupContent.Database => await DumpDatabaseAsync(age.Input, ct),
                    BackupContent.Media => await MediaArchiveWriter.WriteAsync(_uploadsRoot, age.Input, ct),
                    _ => throw new ArgumentOutOfRangeException(nameof(content), content, null),
                };
            }
            catch (IOException ex)
            {
                // Tube rompu : si age est sorti le premier, c'est sa raison qui compte.
                if (await age.FailsWithinAsync(ToolExitGrace))
                    throw new BackupException(await age.DescribeFailureAsync(), ex);
                throw;
            }
            finally
            {
                CloseQuietly(age);
            }

            await pump;
            await age.EnsureSuccessAsync(ct);
            await file.FlushAsync(ct);
            return stats;
        }

        private async Task<BackupArchiveStats> DumpDatabaseAsync(Stream sink, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new BackupException("Chaîne de connexion à la base absente.");

            NpgsqlConnectionStringBuilder connection = new(_connectionString);
            // Format custom compressé (pg_restore sélectif) ; sans statistiques, comme la passe
            // d'infra-vps : le dump se restaure à l'identique sur un Postgres 18 vierge.
            List<string> arguments =
            [
                "--format=custom",
                "--no-statistics",
                "--host", connection.Host ?? "localhost",
                "--port", connection.Port.ToString(CultureInfo.InvariantCulture),
                "--username", connection.Username ?? string.Empty,
                "--dbname", connection.Database ?? string.Empty,
            ];
            Dictionary<string, string> environment = new()
            {
                ["PGPASSWORD"] = connection.Password ?? string.Empty,
                ["PGCONNECT_TIMEOUT"] = "15",
                ["PGSSLMODE"] = ToLibpq(connection.SslMode),
                ["PGAPPNAME"] = "pvzf-sauvegarde",
            };

            await using ExternalProcess dump = ExternalProcess.Start(
                _options.PgDumpPath, arguments, redirectInput: false, environment);
            long bytes = await CopyCountingAsync(dump.Output, sink, ct);
            await dump.EnsureSuccessAsync(ct);
            return new BackupArchiveStats(bytes, 1);
        }

        /// <summary>Ferme l'entrée d'age ; un tube déjà rompu n'a plus rien à fermer.</summary>
        private static void CloseQuietly(ExternalProcess age)
        {
            try
            {
                age.CloseInput();
            }
            catch (IOException)
            {
                // L'outil est déjà sorti : son code de sortie dira pourquoi.
            }
        }

        private static async Task<long> CopyCountingAsync(Stream source, Stream destination, CancellationToken ct)
        {
            byte[] buffer = new byte[BufferSize];
            long total = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, read), ct);
                total += read;
            }
            return total;
        }

        private static string ToLibpq(SslMode mode) => mode switch
        {
            SslMode.Disable => "disable",
            SslMode.Allow => "allow",
            SslMode.Require => "require",
            SslMode.VerifyCA => "verify-ca",
            SslMode.VerifyFull => "verify-full",
            _ => "prefer",
        };
    }
}
