using System.Formats.Tar;
using System.IO.Compression;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.Infrastructure.Services.External.Backup;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Admin.Backups
{
    /// <summary>
    /// Archive des médias (tar.gz relu entrée par entrée) et échecs des outils externes de
    /// <see cref="BackupArchiver"/> remontés en <see cref="BackupException"/> lisible.
    /// </summary>
    public sealed class MediaArchiveWriterTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), $"backup-media-{Guid.NewGuid():N}");

        public void Dispose()
        {
            try { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
            catch { /* best-effort cleanup */ }
        }

        private void Write(string relative, string content)
        {
            string full = Path.Combine(_root, "uploads", relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
        }

        private static async Task<Dictionary<string, string>> ReadAsync(Stream archive)
        {
            archive.Position = 0;
            Dictionary<string, string> entries = new();
            await using GZipStream gzip = new(archive, CompressionMode.Decompress, leaveOpen: true);
            await using TarReader reader = new(gzip);
            while (await reader.GetNextEntryAsync() is { } entry)
            {
                if (entry.EntryType == TarEntryType.Directory)
                {
                    entries[entry.Name] = string.Empty;
                    continue;
                }
                using StreamReader text = new(entry.DataStream!);
                entries[entry.Name] = await text.ReadToEndAsync();
            }
            return entries;
        }

        [Fact]
        public async Task Archive_ContainsEveryFile_UnderUploadsPrefix()
        {
            Write("users/1/avatar/a.webp", "avatar");
            Write("forum-media/b.png", "forum");
            Write("users/2/messages/c.txt", "message");
            using MemoryStream archive = new();

            BackupArchiveStats stats = await MediaArchiveWriter.WriteAsync(Path.Combine(_root, "uploads"), archive, CancellationToken.None);

            Dictionary<string, string> entries = await ReadAsync(archive);
            Assert.Equal(3, stats.Files);
            Assert.Equal("avatar".Length + "forum".Length + "message".Length, stats.PlainBytes);
            Assert.Equal(4, entries.Count);
            Assert.Equal("avatar", entries["uploads/users/1/avatar/a.webp"]);
            Assert.Equal("forum", entries["uploads/forum-media/b.png"]);
            Assert.Equal("message", entries["uploads/users/2/messages/c.txt"]);
        }

        [Fact]
        public async Task MissingUploads_GivesValidEmptyArchive()
        {
            using MemoryStream archive = new();

            BackupArchiveStats stats = await MediaArchiveWriter.WriteAsync(Path.Combine(_root, "absent"), archive, CancellationToken.None);

            Assert.Equal(0, stats.Files);
            Assert.Equal(["uploads/"], (await ReadAsync(archive)).Keys);
        }

        [Fact]
        public async Task Archiver_MissingAgeBinary_FailsWithReadableError()
        {
            Directory.CreateDirectory(_root);
            BackupOptions options = BackupTestDoubles.ConfiguredOptions(_root);
            options.AgePath = Path.Combine(_root, "no-such-age");
            BackupArchiver archiver = new(
                BackupTestDoubles.Wrap(options),
                new ConfigurationBuilder().Build(),
                new FakeEnv(_root));

            BackupException ex = await Assert.ThrowsAsync<BackupException>(() =>
                archiver.CreateAsync(BackupContent.Media, Path.Combine(_root, "out.age"), CancellationToken.None));

            Assert.Contains("introuvable", ex.Message);
        }

        [Fact]
        public async Task Archiver_FailingTool_ReportsExitCode()
        {
            // `dotnet` refuse l'option : code non nul, sortie d'erreur reprise dans le message.
            Directory.CreateDirectory(_root);
            BackupOptions options = BackupTestDoubles.ConfiguredOptions(_root);
            options.AgePath = "dotnet";
            BackupArchiver archiver = new(
                BackupTestDoubles.Wrap(options),
                new ConfigurationBuilder().Build(),
                new FakeEnv(_root));

            BackupException ex = await Assert.ThrowsAsync<BackupException>(() =>
                archiver.CreateAsync(BackupContent.Media, Path.Combine(_root, "out.age"), CancellationToken.None));

            Assert.Contains("a échoué (code", ex.Message);
        }

        private sealed class FakeEnv : IWebHostEnvironment
        {
            public FakeEnv(string root)
            {
                WebRootPath = root;
                ContentRootPath = root;
            }

            public string WebRootPath { get; set; }
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; }
            public string EnvironmentName { get; set; } = "Test";
        }
    }
}
