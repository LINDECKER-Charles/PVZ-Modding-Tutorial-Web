using System.Globalization;
using System.Text.Json;

namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public class AuditLogReader : IAuditLogReader
    {
        private readonly string _logBasePath;

        private const int MaxLimit = 500;
        private const int MaxTrafficDays = 30;
        private const string FilePattern = "audit-*.jsonl";
        private const string FileDateFormat = "yyyy-MM-dd";

        // Méthodes HTTP mutantes prises en compte pour le trafic (lecture GET/HEAD écartée :
        // bruit et volumétrie). Comparaison insensible à la casse, sortie en MAJUSCULES.
        private static readonly HashSet<string> MutatingMethods =
            new(StringComparer.OrdinalIgnoreCase) { "POST", "PATCH", "PUT", "DELETE" };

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

        public Task<TrafficAggregate> AggregateTrafficAsync(
            int days, int topEndpoints, CancellationToken ct = default)
        {
            days = Math.Clamp(days, 1, MaxTrafficDays);
            topEndpoints = Math.Max(1, topEndpoints);

            // Fenêtre [from .. now] en UTC. La granularité « jour » du back-office est UTC :
            // on borne à minuit UTC du premier jour inclus pour des séries stables.
            DateTime now = DateTime.UtcNow;
            DateTime from = now.Date.AddDays(-(days - 1));

            var byMethod = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var byEndpoint = new Dictionary<(string Method, string Path), int>();

            if (!Directory.Exists(_logBasePath))
                return Task.FromResult(Empty(topEndpoints));

            var query = new AuditLogQuery { From = from, To = now };
            List<string> files = Directory.EnumerateFiles(_logBasePath, FilePattern)
                .Where(f => WithinDateRange(f, query))
                .ToList();

            foreach (string file in files)
            {
                if (ct.IsCancellationRequested) break;

                foreach (AuditLogEntry entry in ReadFileForward(file))
                {
                    if (entry.Ts < from || entry.Ts > now) continue;
                    if (string.IsNullOrEmpty(entry.Method) || !MutatingMethods.Contains(entry.Method))
                        continue;

                    string method = entry.Method.ToUpperInvariant();
                    byMethod[method] = byMethod.TryGetValue(method, out int mc) ? mc + 1 : 1;

                    string path = NormalizePath(entry.Path);
                    var key = (method, path);
                    byEndpoint[key] = byEndpoint.TryGetValue(key, out int ec) ? ec + 1 : 1;
                }
            }

            var methods = byMethod
                .Select(kvp => (kvp.Key, kvp.Value))
                .OrderByDescending(m => m.Value)
                .ToList();

            var top = byEndpoint
                .Select(kvp => (kvp.Key.Method, kvp.Key.Path, kvp.Value))
                .OrderByDescending(e => e.Value)
                .ThenBy(e => e.Path, StringComparer.Ordinal)
                .Take(topEndpoints)
                .ToList();

            return Task.FromResult(new TrafficAggregate { Methods = methods, TopEndpoints = top });
        }

        private static TrafficAggregate Empty(int _) => new();

        /// <summary>
        /// Normalise un chemin paramétré pour un regroupement utile : tout segment purement
        /// numérique ou ressemblant à un GUID est rabattu sur <c>{id}</c>
        /// (ex. <c>/api/users/123</c> → <c>/api/users/{id}</c>). La query string est écartée.
        /// </summary>
        internal static string NormalizePath(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "/";

            int q = path.IndexOf('?');
            if (q >= 0) path = path[..q];

            string[] segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0) return "/";

            for (int i = 0; i < segments.Length; i++)
            {
                if (IsNumeric(segments[i]) || Guid.TryParse(segments[i], out _))
                    segments[i] = "{id}";
            }

            return "/" + string.Join('/', segments);
        }

        private static bool IsNumeric(string s)
        {
            if (s.Length == 0) return false;
            foreach (char c in s)
                if (!char.IsDigit(c)) return false;
            return true;
        }

        private static IEnumerable<AuditLogEntry> ReadFileForward(string path)
        {
            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (IOException) { yield break; }

            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                AuditLogEntry? entry;
                try { entry = JsonSerializer.Deserialize<AuditLogEntry>(line); }
                catch (JsonException) { continue; }

                if (entry != null) yield return entry;
            }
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

            if (!string.IsNullOrEmpty(query.MessagePrefix)
                && (entry.Message == null
                    || !entry.Message.StartsWith(query.MessagePrefix, StringComparison.Ordinal)))
                return false;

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
