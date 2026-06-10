using System.IO.Compression;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Logs;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BoilerplateJWT.Tests.Admin
{
    /// <summary>
    /// Couvre <see cref="LogArchiveService"/> : archivage ZIP en flux des logs audit
    /// (<c>audit-*.jsonl</c>) et système (<c>*.log</c>), préfixes de dossier, filtrage
    /// par plage de dates, déduplication quand les deux dossiers coïncident, et flux
    /// laissé ouvert (leaveOpen).
    /// </summary>
    public sealed class LogArchiveServiceTests : IDisposable
    {
        private readonly string _base;
        private readonly string _auditDir;
        private readonly string _systemDir;

        public LogArchiveServiceTests()
        {
            _base = Path.Combine(Path.GetTempPath(), $"log-archive-{Guid.NewGuid():N}");
            _auditDir = Path.Combine(_base, "audit");
            _systemDir = Path.Combine(_base, "system");
            Directory.CreateDirectory(_auditDir);
            Directory.CreateDirectory(_systemDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_base)) Directory.Delete(_base, true); }
            catch { /* best-effort */ }
        }

        private LogArchiveService NewService(bool withSystem = true)
        {
            Dictionary<string, string?> settings = new()
            {
                ["App:LogsPath"] = _auditDir,
                // SystemLogsPath = template de fichier ; le service en extrait le dossier.
                ["App:SystemLogsPath"] = withSystem ? Path.Combine(_systemDir, "app-.log") : null
            };
            IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            return new LogArchiveService(config);
        }

        private void WriteAudit(string name, string content, DateTime? modified = null)
        {
            string path = Path.Combine(_auditDir, name);
            File.WriteAllText(path, content);
            if (modified.HasValue) File.SetLastWriteTimeUtc(path, modified.Value);
        }

        private void WriteSystem(string name, string content, DateTime? modified = null)
        {
            string path = Path.Combine(_systemDir, name);
            File.WriteAllText(path, content);
            if (modified.HasValue) File.SetLastWriteTimeUtc(path, modified.Value);
        }

        private static List<string> EntryNames(MemoryStream ms)
        {
            ms.Position = 0;
            using ZipArchive zip = new(ms, ZipArchiveMode.Read, leaveOpen: true);
            return zip.Entries.Select(e => e.FullName).ToList();
        }

        [Fact]
        public void Ctor_MissingLogsPath_Throws()
        {
            IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?>()).Build();
            Assert.Throws<InvalidOperationException>(() => new LogArchiveService(config));
        }

        [Fact]
        public async Task WriteArchive_IncludesAuditAndSystem_WithPrefixes()
        {
            WriteAudit("audit-2026-06-01.jsonl", "{}");
            WriteSystem("app-2026-06-01.log", "log line");

            using MemoryStream ms = new();
            int count = await NewService().WriteArchiveAsync(ms, null, null);

            Assert.Equal(2, count);
            List<string> names = EntryNames(ms);
            Assert.Contains("audit/audit-2026-06-01.jsonl", names);
            Assert.Contains("system/app-2026-06-01.log", names);
        }

        [Fact]
        public async Task WriteArchive_OnlyMatchesPatterns()
        {
            WriteAudit("audit-x.jsonl", "{}");
            WriteAudit("ignore.txt", "no");      // pattern audit-*.jsonl ne matche pas
            WriteSystem("app.log", "ok");
            WriteSystem("notes.md", "no");        // pattern *.log ne matche pas

            using MemoryStream ms = new();
            int count = await NewService().WriteArchiveAsync(ms, null, null);

            Assert.Equal(2, count);
            List<string> names = EntryNames(ms);
            Assert.DoesNotContain(names, n => n.Contains("ignore") || n.Contains("notes"));
        }

        [Fact]
        public async Task WriteArchive_PreservesContent()
        {
            WriteAudit("audit-1.jsonl", "hello-audit");

            using MemoryStream ms = new();
            await NewService(withSystem: false).WriteArchiveAsync(ms, null, null);

            ms.Position = 0;
            using ZipArchive zip = new(ms, ZipArchiveMode.Read);
            ZipArchiveEntry entry = Assert.Single(zip.Entries);
            using StreamReader reader = new(entry.Open());
            Assert.Equal("hello-audit", reader.ReadToEnd());
        }

        [Fact]
        public async Task WriteArchive_FromFilter_ExcludesOlderFiles()
        {
            WriteAudit("audit-old.jsonl", "{}", new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));
            WriteAudit("audit-new.jsonl", "{}", new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc));

            using MemoryStream ms = new();
            int count = await NewService(withSystem: false)
                .WriteArchiveAsync(ms, new DateTime(2026, 5, 1), null);

            Assert.Equal(1, count);
            Assert.Contains("audit/audit-new.jsonl", EntryNames(ms));
        }

        [Fact]
        public async Task WriteArchive_ToFilter_IsInclusiveOnDay()
        {
            WriteAudit("audit-keep.jsonl", "{}", new DateTime(2026, 6, 1, 23, 30, 0, DateTimeKind.Utc));
            WriteAudit("audit-drop.jsonl", "{}", new DateTime(2026, 6, 2, 0, 30, 0, DateTimeKind.Utc));

            using MemoryStream ms = new();
            int count = await NewService(withSystem: false)
                .WriteArchiveAsync(ms, null, new DateTime(2026, 6, 1));

            Assert.Equal(1, count);
            Assert.Contains("audit/audit-keep.jsonl", EntryNames(ms));
        }

        [Fact]
        public async Task WriteArchive_MissingSystemDir_StillArchivesAudit()
        {
            WriteAudit("audit-1.jsonl", "{}");
            Directory.Delete(_systemDir, true);

            using MemoryStream ms = new();
            int count = await NewService().WriteArchiveAsync(ms, null, null);

            Assert.Equal(1, count);
        }

        [Fact]
        public async Task WriteArchive_SameDirForBoth_DoesNotDoubleScan()
        {
            // SystemLogsPath pointe vers le même dossier que l'audit -> pas de second passage.
            WriteAudit("audit-1.jsonl", "{}");
            WriteAudit("app.log", "ok");

            Dictionary<string, string?> settings = new()
            {
                ["App:LogsPath"] = _auditDir,
                ["App:SystemLogsPath"] = Path.Combine(_auditDir, "app-.log")
            };
            IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
            LogArchiveService svc = new(config);

            using MemoryStream ms = new();
            int count = await svc.WriteArchiveAsync(ms, null, null);

            // Seul le passage audit s'exécute (pattern audit-*.jsonl) -> 1 fichier, pas de doublon system.
            Assert.Equal(1, count);
        }

        [Fact]
        public async Task WriteArchive_LeavesOutputStreamOpen()
        {
            WriteAudit("audit-1.jsonl", "{}");

            MemoryStream ms = new();
            await NewService(withSystem: false).WriteArchiveAsync(ms, null, null);

            // leaveOpen: true -> le flux reste utilisable après l'écriture.
            Assert.True(ms.CanWrite);
            ms.WriteByte(0);
            ms.Dispose();
        }

        [Fact]
        public async Task WriteArchive_NoFiles_ReturnsZero()
        {
            using MemoryStream ms = new();
            int count = await NewService().WriteArchiveAsync(ms, null, null);
            Assert.Equal(0, count);
        }
    }
}
