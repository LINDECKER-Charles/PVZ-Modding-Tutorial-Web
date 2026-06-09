using System.IO.Compression;
using Microsoft.Extensions.Configuration;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Logs
{
    /// <summary>
    /// Archive les fichiers de logs sur disque en flux ZIP. Deux sources :
    /// l'audit applicatif (<c>App:LogsPath</c>, <c>audit-*.jsonl</c>) et les logs
    /// système Serilog (dossier de <c>App:SystemLogsPath</c>, <c>*.log</c>). Chaque
    /// fichier est copié en streaming dans une entrée ZIP — aucun chargement intégral
    /// en mémoire — et regroupé sous un préfixe de dossier dans l'archive.
    /// </summary>
    public sealed class LogArchiveService : ILogArchiveService
    {
        private readonly string _auditDir;
        private readonly string? _systemDir;

        public LogArchiveService(IConfiguration config)
        {
            string auditPath = config["App:LogsPath"]
                ?? throw new InvalidOperationException("App:LogsPath manquant");
            _auditDir = Path.GetFullPath(auditPath);

            // SystemLogsPath est un template de fichier (app-.log) : on en extrait le dossier.
            string? systemPath = config["App:SystemLogsPath"];
            _systemDir = string.IsNullOrWhiteSpace(systemPath)
                ? null
                : Path.GetDirectoryName(Path.GetFullPath(systemPath));
        }

        public async Task<int> WriteArchiveAsync(Stream output, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            // leaveOpen: true -> on ne ferme pas le flux de réponse HTTP sous-jacent.
            using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);

            int count = 0;
            count += await AddDirectoryAsync(zip, _auditDir, "audit", "audit-*.jsonl", from, to, ct);

            if (_systemDir is not null && !PathsEqual(_systemDir, _auditDir))
                count += await AddDirectoryAsync(zip, _systemDir, "system", "*.log", from, to, ct);

            return count;
        }

        private static async Task<int> AddDirectoryAsync(
            ZipArchive zip, string dir, string entryPrefix, string pattern,
            DateTime? from, DateTime? to, CancellationToken ct)
        {
            if (!Directory.Exists(dir)) return 0;

            int added = 0;
            foreach (string file in Directory.EnumerateFiles(dir, pattern, SearchOption.TopDirectoryOnly))
            {
                ct.ThrowIfCancellationRequested();

                DateTime modifiedUtc;
                try
                {
                    modifiedUtc = File.GetLastWriteTimeUtc(file);
                }
                catch (IOException) { continue; }

                if (from.HasValue && modifiedUtc < from.Value.Date) continue;
                if (to.HasValue && modifiedUtc > to.Value.Date.AddDays(1).AddTicks(-1)) continue;

                ZipArchiveEntry entry = zip.CreateEntry(
                    $"{entryPrefix}/{Path.GetFileName(file)}", CompressionLevel.Optimal);

                try
                {
                    await using FileStream source = new(
                        file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
                        bufferSize: 81920, useAsync: true);
                    await using Stream target = entry.Open();
                    await source.CopyToAsync(target, ct);
                    added++;
                }
                catch (IOException)
                {
                    // Fichier verrouillé / supprimé entre l'énumération et l'ouverture : on l'ignore.
                }
            }

            return added;
        }

        private static bool PathsEqual(string a, string b) =>
            string.Equals(
                Path.TrimEndingDirectorySeparator(a),
                Path.TrimEndingDirectorySeparator(b),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
