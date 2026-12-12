namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public interface IAuditLogReader
    {
        Task<AuditLogPage> QueryAsync(AuditLogQuery query, CancellationToken ct = default);

        /// <summary>
        /// Agrège le trafic mutant (POST/PATCH/PUT/DELETE) du journal d'audit sur les
        /// <paramref name="days"/> derniers jours (UTC). Retourne le décompte par méthode
        /// et le top <paramref name="topEndpoints"/> des chemins (normalisés : segments
        /// numériques / GUID rabattus sur <c>{id}</c>) par nombre d'appels.
        /// </summary>
        Task<TrafficAggregate> AggregateTrafficAsync(int days, int topEndpoints, CancellationToken ct = default);
    }

    /// <summary>Résultat brut de l'agrégation trafic depuis l'audit (consommé par AdminStatsService).</summary>
    public sealed class TrafficAggregate
    {
        /// <summary>Décompte des requêtes par méthode HTTP mutante (clé en MAJUSCULES).</summary>
        public IReadOnlyList<(string Method, int Count)> Methods { get; init; } = Array.Empty<(string, int)>();

        /// <summary>Top endpoints (méthode + chemin normalisé) triés par appels décroissants.</summary>
        public IReadOnlyList<(string Method, string Path, int Hits)> TopEndpoints { get; init; } =
            Array.Empty<(string, string, int)>();
    }

    public class AuditLogQuery
    {
        public int? UserId { get; set; }
        public string? Action { get; set; }
        public List<string>? Methods { get; set; }
        public string? Path { get; set; }
        public string? Ip { get; set; }
        public int? Status { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int Limit { get; set; } = 50;
        public int Offset { get; set; } = 0;

        /// <summary>
        /// User IDs whose entries must be excluded from the result. Used to
        /// enforce cross-role visibility rules (e.g. an ADMIN cannot see a
        /// SUPER_ADMIN's audit trail).
        /// </summary>
        public HashSet<int>? ExcludeUserIds { get; set; }

        /// <summary>
        /// Préfixe exact (ordinal) du message : rattache des entrées à un sujet encodé en tête de
        /// message (ex. journal d'utilisation d'un jeton MCP, <c>token=12 </c>).
        /// </summary>
        public string? MessagePrefix { get; set; }
    }

    public class AuditLogPage
    {
        public List<AuditLogEntry> Entries { get; set; } = new();
        public bool HasMore { get; set; }
    }
}
