using System.Globalization;
using System.Text.Json;

namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public class AuditLogReader : IAuditLogReader
    {
        private readonly string _logBasePath;

        private const int MaxLimit = 500;
        private const string FilePattern = "audit-*.jsonl";
        private const string FileDateFormat = "yyyy-MM-dd";

        public AuditLogReader(string logBasePath)
        {
            _logBasePath = logBasePath;
        }

        public Task<AuditLogPage> QueryAsync(AuditLogQuery query, CancellationToken ct = default)
        {
            int limit = Math.Clamp(query.Limit, 1, MaxLimit);
            int offset = Math.Max(0, query.Offset);

            AuditLogPage page = new() { Entries = new List<AuditLogEntry>(limit) };

            if (!Directory.Exists(_logBasePath)) return Task.FromResult(page);

            List<string> files = Directory.EnumerateFiles(_logBasePath, FilePattern)
                .Where(f => WithinDateRange(f, query))
                .OrderByDescending(f => f, StringComparer.Ordinal)
                .ToList();

            int skipped = 0;

            foreach (string file in files)
            {
                if (ct.IsCancellationRequested) break;

                foreach (AuditLogEntry entry in ReadFileReverse(file))
                {
                    if (ct.IsCancellationRequested) break;
                    if (!Matches(entry, query)) continue;

                    if (skipped < offset)
                    {
                        skipped++;
                        continue;
                    }

                    if (page.Entries.Count < limit)
                    {
                        page.Entries.Add(entry);
                    }
                    else
                    {
                        page.HasMore = true;
                        return Task.FromResult(page);
                    }
                }
            }

            return Task.FromResult(page);
        }

        private static IEnumerable<AuditLogEntry> ReadFileReverse(string path)
        {
            string[] lines;
            try
            {
                lines = File.ReadAllLines(path);
            }
            catch (IOException)
            {
                yield break;
            }

            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                AuditLogEntry? entry;
                try
                {
                    entry = JsonSerializer.Deserialize<AuditLogEntry>(line);
                }
                catch (JsonException)
                {
                    continue;
                }

                if (entry != null) yield return entry;
            }
        }

        private static bool Matches(AuditLogEntry entry, AuditLogQuery query)
        {
            if (query.UserId.HasValue && entry.UserId != query.UserId.Value) return false;

            if (query.ExcludeUserIds != null
                && entry.UserId.HasValue
                && query.ExcludeUserIds.Contains(entry.UserId.Value))
                return false;

            if (!string.IsNullOrEmpty(query.Action)
                && !string.Equals(entry.Action, query.Action, StringComparison.OrdinalIgnoreCase))
                return false;

            if (query.Methods != null && query.Methods.Count > 0)
            {
                if (string.IsNullOrEmpty(entry.Method)) return false;
                if (!query.Methods.Any(m => string.Equals(m, entry.Method, StringComparison.OrdinalIgnoreCase)))
                    return false;
            }

            if (!string.IsNullOrEmpty(query.Path)
                && (entry.Path == null
                    || entry.Path.IndexOf(query.Path, StringComparison.OrdinalIgnoreCase) < 0))
                return false;

            if (!string.IsNullOrEmpty(query.Ip)
                && (entry.Ip == null
                    || entry.Ip.IndexOf(query.Ip, StringComparison.OrdinalIgnoreCase) < 0))
                return false;

            if (query.Status.HasValue && entry.Status != query.Status.Value) return false;

            if (query.From.HasValue && entry.Ts < query.From.Value) return false;
            if (query.To.HasValue && entry.Ts > query.To.Value) return false;
            return true;
        }

        private static bool WithinDateRange(string filePath, AuditLogQuery query)
        {
            if (!query.From.HasValue && !query.To.HasValue) return true;

            string name = Path.GetFileNameWithoutExtension(filePath);
            if (!name.StartsWith("audit-")) return true;

            if (!DateTime.TryParseExact(
                    name.Substring("audit-".Length),
                    FileDateFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out DateTime fileDate))
            {
                return true;
            }

            if (query.From.HasValue && fileDate.Date < query.From.Value.Date) return false;
            if (query.To.HasValue && fileDate.Date > query.To.Value.Date) return false;
            return true;
        }
    }
}
