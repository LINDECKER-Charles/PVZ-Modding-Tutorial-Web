using System.Text.Json;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BoilerplateJWT.Tests.Logger
{
    /// <summary>
    /// Tests de <see cref="FileAuditLogger"/> : écriture JSONL append-only dans un dossier temp,
    /// filtrage des méthodes en lecture seule (GET/HEAD/OPTIONS), enrichissement HTTP via
    /// <c>BuildEntry</c> (méthode, path, IP, UA tronqué) et horodatage par défaut.
    /// </summary>
    public sealed class FileAuditLoggerTests : IDisposable
    {
        private readonly string _dir;

        public FileAuditLoggerTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "pvzf-audit-" + Guid.NewGuid().ToString("N"));
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch { /* best-effort */ }
        }

        private List<AuditLogEntry> ReadAllEntries()
        {
            string file = Directory.EnumerateFiles(_dir, "audit-*.jsonl").Single();
            return File.ReadAllLines(file)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Select(l => JsonSerializer.Deserialize<AuditLogEntry>(l)!)
                .ToList();
        }

        [Fact]
        public async Task LogAsync_WritesJsonlEntry_WithTimestamp()
        {
            FileAuditLogger logger = new(_dir);

            await logger.LogAsync("USER_X", 42, "hello");

            AuditLogEntry entry = Assert.Single(ReadAllEntries());
            Assert.Equal("USER_X", entry.Action);
            Assert.Equal(42, entry.UserId);
            Assert.Equal("hello", entry.Message);
            Assert.NotEqual(default, entry.Ts);
        }

        [Fact]
        public async Task LogAsync_AppendsMultipleEntries()
        {
            FileAuditLogger logger = new(_dir);

            await logger.LogAsync("A", 1, "one");
            await logger.LogAsync("B", 2, "two");

            Assert.Equal(2, ReadAllEntries().Count);
        }

        [Fact]
        public async Task LogAsync_IgnoresReadOnlyMethods()
        {
            FileAuditLogger logger = new(_dir);

            await logger.LogAsync(new AuditLogEntry { Action = "READ", Method = "GET" });

            Assert.False(Directory.Exists(_dir) && Directory.EnumerateFiles(_dir, "audit-*.jsonl").Any());
        }

        [Fact]
        public async Task LogAsync_DefaultsTimestampWhenUnset()
        {
            FileAuditLogger logger = new(_dir);

            await logger.LogAsync(new AuditLogEntry { Action = "POST_ACTION", Method = "POST" });

            AuditLogEntry entry = Assert.Single(ReadAllEntries());
            Assert.NotEqual(default, entry.Ts);
        }

        [Fact]
        public void BuildEntry_EnrichesFromHttpContext_AndTruncatesUserAgent()
        {
            DefaultHttpContext ctx = new();
            ctx.Request.Method = "POST";
            ctx.Request.Path = "/api/x";
            ctx.Request.Headers.UserAgent = new string('u', 600);
            ctx.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.1");

            AuditLogEntry entry = FileAuditLogger.BuildEntry("ACT", 7, "msg", ctx);

            Assert.Equal("POST", entry.Method);
            Assert.Equal("/api/x", entry.Path);
            Assert.Equal("10.0.0.1", entry.Ip);
            Assert.Equal(500, entry.Ua!.Length); // UA tronqué à 500
        }

        [Fact]
        public void BuildEntry_NullContext_LeavesHttpFieldsNull_AndNullEmptyMessage()
        {
            AuditLogEntry entry = FileAuditLogger.BuildEntry("ACT", null, "", null);

            Assert.Null(entry.Method);
            Assert.Null(entry.Path);
            Assert.Null(entry.Ip);
            Assert.Null(entry.Ua);
            Assert.Null(entry.Message); // message vide -> null
        }
    }
}
