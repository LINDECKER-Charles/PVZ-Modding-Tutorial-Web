using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;

namespace BoilerplateJWT.IntegrationTests.Infrastructure;

/// <summary>
/// Doubles des effets de bord hors base (journal d'audit fichier, notifications temps réel,
/// stockage des médias), mêmes choix que les tests unitaires : la base est la seule dépendance
/// réelle exercée par les tests de services.
/// </summary>
public sealed class NoOpAuditLogger : IAuditLogger
{
    public static readonly NoOpAuditLogger Instance = new();

    public Task LogAsync(string action, int? userId, string message) => Task.CompletedTask;

    public Task LogAsync(AuditLogEntry entry) => Task.CompletedTask;
}

public sealed class NoOpNotificationService : INotificationService
{
    public static readonly NoOpNotificationService Instance = new();

    public Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null) =>
        Task.CompletedTask;

    public Task CreateAsync(int userId, string type, string message, string? link = null) => Task.CompletedTask;

    public Task<PagedResult<NotificationDto>> ListForUser(int userId, int limit, int offset) => throw new NotSupportedException();
    public Task<int> CountUnread(int userId) => throw new NotSupportedException();
    public Task<bool> MarkRead(int userId, int notificationId) => throw new NotSupportedException();
    public Task MarkAllRead(int userId) => throw new NotSupportedException();
    public Task MarkAsReadAsync(int userId, int notificationId) => throw new NotSupportedException();
    public Task MarkAllAsReadAsync(int userId) => throw new NotSupportedException();
    public Task ClearAllAsync(int userId) => throw new NotSupportedException();
    public Task<List<BoilerplateJWT.Domain.Entities.Users.Notification>> GetUserNotifications(int userId) => throw new NotSupportedException();
}

public sealed class NoOpFileUploadService : IFileUploadService
{
    public static readonly NoOpFileUploadService Instance = new();

    public Task<string> UploadAsync(IFormFile file, string targetFolder, string[] allowedExtensions, long maxSizeBytes, string? fileName = null) =>
        Task.FromResult(string.Empty);

    public Task DeleteAsync(string relativePath) => Task.CompletedTask;

    public Task DeleteWithDerivativesAsync(string relativePath) => Task.CompletedTask;

    public Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder) =>
        Task.FromResult<string?>($"{destFolder.TrimEnd('/')}/{Path.GetFileName(sourceRelative)}");
}

/// <summary>Pas de dérivés WebP : l'original sert de rendu (ImageSharp hors périmètre).</summary>
public sealed class NoOpImageProcessing : IImageProcessingService
{
    public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath) =>
        Task.FromResult(new ImageDerivativesResult(relativeOriginalPath, string.Empty, 1, 1));

    public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath, IReadOnlyCollection<int> targetWidths) =>
        Task.FromResult(new ImageDerivativesResult(relativeOriginalPath, string.Empty, 1, 1));

    public Task<string?> GetOrCreateVariantAsync(string relativeOriginalPath, int maxDimension) => Task.FromResult<string?>(null);
}

/// <summary>Racine web temporaire (médias réellement écrits par <see cref="FileUploadService"/>), supprimée à la libération.</summary>
public sealed class TempWebHostEnvironment : IWebHostEnvironment, IDisposable
{
    public TempWebHostEnvironment()
    {
        WebRootPath = Path.Combine(Path.GetTempPath(), $"pvzf-it-www-{Guid.NewGuid():N}");
        Directory.CreateDirectory(WebRootPath);
        ContentRootPath = WebRootPath;
    }

    public string WebRootPath { get; set; }
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string ApplicationName { get; set; } = "pvzf-it";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string ContentRootPath { get; set; }
    public string EnvironmentName { get; set; } = "Testing";

    public IEnumerable<string> Files() =>
        Directory.EnumerateFiles(WebRootPath, "*", SearchOption.AllDirectories);

    public void Dispose()
    {
        try { Directory.Delete(WebRootPath, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>Bucket jamais sollicité : sans configuration S3, le service d'état ne liste rien.</summary>
public sealed class UnusedBackupStore : IBackupStore
{
    public Task UploadAsync(string key, string filePath, CancellationToken ct) => throw new NotSupportedException();
    public Task<IReadOnlyList<BackupStoredObject>> ListAsync(string prefix, CancellationToken ct) => throw new NotSupportedException();
    public Task DeleteAsync(string key, CancellationToken ct) => throw new NotSupportedException();
}

public sealed class IdleBackupService : IBackupService
{
    public BackupRunState GetState() => new(Running: false, Trigger: null, StartedAt: null, LastRun: null);
    public BackupStartOutcome TryStartManual(int? userId) => throw new NotSupportedException();
    public Task<BackupRunResult?> RunNightlyAsync(CancellationToken ct) => throw new NotSupportedException();
}
