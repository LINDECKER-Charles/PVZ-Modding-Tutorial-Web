using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.Tests.Admin.Backups
{
    /// <summary>Doublures partagées des tests de sauvegarde : bucket en mémoire, archiveur, horloge.</summary>
    internal static class BackupTestDoubles
    {
        public static BackupOptions ConfiguredOptions(string workDirectory, string environment = "test") => new()
        {
            Enabled = true,
            Environment = environment,
            AgeRecipient = "age1jpqh4pxlxf76y7hz5y8m8gqd67f3f4fqlmt2fgjs3ftf9rnnzydszxfplh",
            WorkDirectory = workDirectory,
            RetentionDays = 30,
            LateAfterHours = 26,
            S3 = new BackupS3Options
            {
                ServiceUrl = "https://s3.example.invalid",
                Bucket = "bucket",
                AccessKeyId = "id",
                SecretAccessKey = "secret",
            },
        };

        public static IOptions<BackupOptions> Wrap(BackupOptions options) => Options.Create(options);
    }

    /// <summary>Bucket en mémoire : objets courants seulement, suppressions consignées.</summary>
    internal sealed class InMemoryBackupStore : IBackupStore
    {
        private readonly Dictionary<string, BackupStoredObject> _objects = new(StringComparer.Ordinal);
        private readonly Func<DateTimeOffset> _now;

        public InMemoryBackupStore(Func<DateTimeOffset> now) => _now = now;

        public List<string> Uploaded { get; } = new();
        public List<string> Deleted { get; } = new();
        public Exception? ListFailure { get; set; }
        public Exception? UploadFailure { get; set; }
        public List<bool> FileExistedAtUpload { get; } = new();

        public IReadOnlyCollection<BackupStoredObject> Objects => _objects.Values;

        public void Seed(string key, long bytes, DateTimeOffset lastModified) =>
            _objects[key] = new BackupStoredObject(key, bytes, lastModified);

        public Task UploadAsync(string key, string filePath, CancellationToken ct)
        {
            if (UploadFailure != null)
                throw UploadFailure;
            FileExistedAtUpload.Add(File.Exists(filePath));
            Uploaded.Add(key);
            _objects[key] = new BackupStoredObject(key, new FileInfo(filePath).Length, _now());
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<BackupStoredObject>> ListAsync(string prefix, CancellationToken ct)
        {
            if (ListFailure != null)
                throw ListFailure;
            IReadOnlyList<BackupStoredObject> list = _objects.Values
                .Where(o => o.Key.StartsWith(prefix, StringComparison.Ordinal))
                .ToList();
            return Task.FromResult(list);
        }

        public Task DeleteAsync(string key, CancellationToken ct)
        {
            Deleted.Add(key);
            _objects.Remove(key);
            return Task.CompletedTask;
        }
    }

    /// <summary>Archiveur qui écrit quelques octets, ou échoue, ou attend qu'on le libère.</summary>
    internal sealed class StubArchiver : IBackupArchiver
    {
        public List<BackupContent> Requested { get; } = new();
        public List<string> Paths { get; } = new();
        public BackupException? Failure { get; set; }
        public TaskCompletionSource? Gate { get; set; }
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<BackupArchiveStats> CreateAsync(BackupContent content, string destinationPath, CancellationToken ct)
        {
            Requested.Add(content);
            Paths.Add(destinationPath);
            Entered.TrySetResult();
            if (Gate != null)
                await Gate.Task.WaitAsync(ct);
            await File.WriteAllBytesAsync(destinationPath, new byte[content == BackupContent.Database ? 10 : 20], ct);
            if (Failure != null)
                throw Failure;
            return new BackupArchiveStats(100, content == BackupContent.Database ? 1 : 3);
        }
    }

    internal sealed class ManualTimeProvider : TimeProvider
    {
        public ManualTimeProvider(DateTimeOffset now) => Now = now;

        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }

    internal sealed class BackupAuditRecorder : IAuditLogger
    {
        public List<AuditLogEntry> Entries { get; } = new();

        public Task LogAsync(string action, int? userId, string message)
        {
            Entries.Add(new AuditLogEntry { Action = action, UserId = userId, Message = message });
            return Task.CompletedTask;
        }

        public Task LogAsync(AuditLogEntry entry)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }

    internal sealed class StubLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public void StopApplication() { }
    }
}
