using System.Text.Json;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Xunit;

namespace BoilerplateJWT.Tests.Logger
{
    /// <summary>
    /// Tests d'<see cref="AuditLogReader"/> sur des fichiers JSONL temporaires : tri par
    /// fichier (date) puis ligne (reverse, plus récent d'abord), pagination (limit/offset/HasMore),
    /// filtres (userId, action, méthode, path, ip, status, plage de dates), exclusion d'IDs,
    /// résilience aux lignes corrompues et fenêtrage des fichiers par date.
    /// </summary>
    public sealed class AuditLogReaderTests : IDisposable
    {
        private readonly string _dir;
        private readonly AuditLogReader _reader;

        public AuditLogReaderTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "pvzf-auditread-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _reader = new AuditLogReader(_dir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch { /* best-effort */ }
        }

        private void WriteFile(string dateSuffix, params AuditLogEntry[] entries)
        {
            string path = Path.Combine(_dir, $"audit-{dateSuffix}.jsonl");
            File.AppendAllLines(path, entries.Select(e => JsonSerializer.Serialize(e)));
        }

        private static AuditLogEntry E(
            string action, int? userId, DateTime ts,
            string? method = null, string? path = null, string? ip = null, int? status = null) =>
            new() { Action = action, UserId = userId, Ts = ts, Method = method, Path = path, Ip = ip, Status = status };

        [Fact]
        public async Task Query_MissingDirectory_ReturnsEmpty()
        {
            AuditLogReader reader = new(Path.Combine(_dir, "does-not-exist"));
            AuditLogPage page = await reader.QueryAsync(new AuditLogQuery());
            Assert.Empty(page.Entries);
            Assert.False(page.HasMore);
        }

        [Fact]
        public async Task Query_ReturnsMostRecentFirst_AcrossFilesAndLines()
        {
            DateTime d1 = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
            DateTime d2 = new(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc);
            WriteFile("2026-01-01", E("OLD1", 1, d1), E("OLD2", 1, d1.AddMinutes(5)));
            WriteFile("2026-01-02", E("NEW1", 1, d2));

            AuditLogPage page = await _reader.QueryAsync(new AuditLogQuery { Limit = 50 });

            // Fichier le plus récent d'abord (tri descendant des noms), puis lignes en reverse.
            Assert.Equal(3, page.Entries.Count);
            Assert.Equal("NEW1", page.Entries[0].Action);
            Assert.Equal("OLD2", page.Entries[1].Action);
            Assert.Equal("OLD1", page.Entries[2].Action);
        }

        [Fact]
        public async Task Query_Pagination_LimitOffset_AndHasMore()
        {
            DateTime d = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
            WriteFile("2026-03-01",
                E("A", 1, d), E("B", 1, d.AddMinutes(1)), E("C", 1, d.AddMinutes(2)));

            // Reverse order in file: C, B, A. Offset 1 skips C; limit 1 returns B; HasMore=true.
            AuditLogPage page = await _reader.QueryAsync(new AuditLogQuery { Limit = 1, Offset = 1 });

            AuditLogEntry only = Assert.Single(page.Entries);
            Assert.Equal("B", only.Action);
            Assert.True(page.HasMore);
        }

        [Fact]
        public async Task Query_FiltersByUserId_Action_Method_Path_Ip_Status()
        {
            DateTime d = new(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            WriteFile("2026-04-01",
                E("LOGIN", 1, d, method: "POST", path: "/api/auth/login", ip: "10.0.0.1", status: 200),
                E("LOGIN", 2, d.AddMinutes(1), method: "GET", path: "/api/other", ip: "192.168.1.1", status: 401));

            Assert.Single((await _reader.QueryAsync(new AuditLogQuery { UserId = 1 })).Entries);
            // Action est case-insensitive : "login" matche les deux entrées LOGIN.
            Assert.Equal(2, (await _reader.QueryAsync(new AuditLogQuery { Action = "login" })).Entries.Count);
            Assert.Equal(2, (await _reader.QueryAsync(new AuditLogQuery { Action = "LOGIN" })).Entries.Count);
            Assert.Single((await _reader.QueryAsync(new AuditLogQuery { Methods = new() { "post" } })).Entries);
            Assert.Single((await _reader.QueryAsync(new AuditLogQuery { Path = "auth/login" })).Entries);
            Assert.Single((await _reader.QueryAsync(new AuditLogQuery { Ip = "10.0.0" })).Entries);
            Assert.Single((await _reader.QueryAsync(new AuditLogQuery { Status = 401 })).Entries);
        }

        [Fact]
        public async Task Query_ExcludeUserIds_RemovesMatchingEntries()
        {
            DateTime d = new(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            WriteFile("2026-05-01", E("X", 1, d), E("Y", 99, d.AddMinutes(1)));

            AuditLogPage page = await _reader.QueryAsync(
                new AuditLogQuery { ExcludeUserIds = new HashSet<int> { 99 } });

            AuditLogEntry only = Assert.Single(page.Entries);
            Assert.Equal(1, only.UserId);
        }

        [Fact]
        public async Task Query_DateRange_FiltersByEntryTimestamp()
        {
            DateTime jan2 = new(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc);
            DateTime jan3 = new(2026, 1, 3, 12, 0, 0, DateTimeKind.Utc);
            WriteFile("2026-01-02", E("D2", 1, jan2));
            WriteFile("2026-01-03", E("D3", 1, jan3));

            AuditLogPage page = await _reader.QueryAsync(new AuditLogQuery
            {
                From = new DateTime(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc),
                To = new DateTime(2026, 1, 3, 23, 59, 59, DateTimeKind.Utc)
            });

            AuditLogEntry only = Assert.Single(page.Entries);
            Assert.Equal("D3", only.Action);
        }

        [Fact]
        public async Task Query_SkipsCorruptLines()
        {
            DateTime d = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
            string path = Path.Combine(_dir, "audit-2026-06-01.jsonl");
            File.WriteAllLines(path, new[]
            {
                JsonSerializer.Serialize(E("OK", 1, d)),
                "{ this is not valid json",
                "",
                JsonSerializer.Serialize(E("OK2", 1, d.AddMinutes(1)))
            });

            AuditLogPage page = await _reader.QueryAsync(new AuditLogQuery());

            Assert.Equal(2, page.Entries.Count); // lignes invalides/vides ignorées
        }
    }
}
