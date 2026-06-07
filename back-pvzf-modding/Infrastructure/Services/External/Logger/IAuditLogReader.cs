namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public interface IAuditLogReader
    {
        Task<AuditLogPage> QueryAsync(AuditLogQuery query, CancellationToken ct = default);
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
    }

    public class AuditLogPage
    {
        public List<AuditLogEntry> Entries { get; set; } = new();
        public bool HasMore { get; set; }
    }
}
