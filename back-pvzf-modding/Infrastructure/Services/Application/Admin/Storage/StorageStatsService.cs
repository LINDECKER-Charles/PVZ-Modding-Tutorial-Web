using BoilerplateJWT.API_Layer.Dtos.Admin;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.Memory;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage
{
    /// <summary>
    /// Scan disque de <c>wwwroot</c> mémoïsé. Le calcul est sérialisé par un
    /// <see cref="SemaphoreSlim"/> pour qu'un afflux de requêtes concurrentes ne
    /// déclenche pas plusieurs scans simultanés (stampede). Tous les chemins exposés
    /// sont rendus relatifs à <c>wwwroot</c> pour ne jamais divulguer le FS serveur.
    /// </summary>
    public sealed class StorageStatsService : IStorageStatsService
    {
        private const string CacheKey = "admin:storage-stats";
        private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);
        private const int TopFilesCount = 20;

        private readonly string _root;
        private readonly IMemoryCache _cache;
        private readonly SemaphoreSlim _gate = new(1, 1);

        public StorageStatsService(IWebHostEnvironment env, IMemoryCache cache)
        {
            // WebRootPath peut être null si wwwroot n'existe pas encore au démarrage.
            _root = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
            _cache = cache;
        }

        public async Task<StorageStats> GetAsync(CancellationToken ct = default)
        {
            if (_cache.TryGetValue(CacheKey, out StorageStats? cached) && cached is not null)
                return cached with { FromCache = true };

            return await ComputeAndCacheAsync(ct);
        }

        public Task<StorageStats> RecalculateAsync(CancellationToken ct = default) =>
            ComputeAndCacheAsync(ct);

        private async Task<StorageStats> ComputeAndCacheAsync(CancellationToken ct)
        {
            await _gate.WaitAsync(ct);
            try
            {
                // Un autre appelant a pu peupler le cache pendant l'attente du verrou.
                if (_cache.TryGetValue(CacheKey, out StorageStats? cached) && cached is not null)
                    return cached with { FromCache = true };

                StorageStats stats = await Task.Run(() => Scan(ct), ct);
                _cache.Set(CacheKey, stats, CacheTtl);
                return stats;
            }
            finally
            {
                _gate.Release();
            }
        }

        private StorageStats Scan(CancellationToken ct)
        {
            DateTime now = DateTime.UtcNow;

            if (!Directory.Exists(_root))
            {
                return new StorageStats(0, 0, Array.Empty<StorageFolderStat>(),
                    Array.Empty<StorageExtensionStat>(), Array.Empty<StorageFileStat>(), now, false);
            }

            long total = 0;
            int fileCount = 0;
            var folders = new Dictionary<string, (long Bytes, int Files)>(StringComparer.OrdinalIgnoreCase);
            var extensions = new Dictionary<string, (long Bytes, int Files)>(StringComparer.OrdinalIgnoreCase);
            // Min-heap manuel via liste triée tronquée : on garde uniquement le top N.
            var topFiles = new List<StorageFileStat>(TopFilesCount + 1);
            long topThreshold = 0;

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            foreach (string path in Directory.EnumerateFiles(_root, "*", options))
            {
                ct.ThrowIfCancellationRequested();

                long size;
                try
                {
                    size = new FileInfo(path).Length;
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                total += size;
                fileCount++;

                string relative = Path.GetRelativePath(_root, path).Replace('\\', '/');

                string topFolder = FirstSegment(relative);
                Accumulate(folders, topFolder, size);

                string ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
                Accumulate(extensions, ext, size);

                if (topFiles.Count < TopFilesCount || size > topThreshold)
                {
                    InsertTop(topFiles, new StorageFileStat(relative, size));
                    if (topFiles.Count > TopFilesCount) topFiles.RemoveAt(topFiles.Count - 1);
                    topThreshold = topFiles.Count > 0 ? topFiles[^1].Bytes : 0;
                }
            }

            return new StorageStats(
                total,
                fileCount,
                folders.Select(kvp => new StorageFolderStat(kvp.Key, kvp.Value.Bytes, kvp.Value.Files))
                       .OrderByDescending(f => f.Bytes).ToList(),
                extensions.Select(kvp => new StorageExtensionStat(kvp.Key, kvp.Value.Bytes, kvp.Value.Files))
                          .OrderByDescending(e => e.Bytes).ToList(),
                topFiles,
                now,
                false);
        }

        private static void Accumulate(Dictionary<string, (long Bytes, int Files)> map, string key, long size)
        {
            map.TryGetValue(key, out (long Bytes, int Files) cur);
            map[key] = (cur.Bytes + size, cur.Files + 1);
        }

        /// <summary>Insertion triée descendante dans la liste du top N (taille bornée par l'appelant).</summary>
        private static void InsertTop(List<StorageFileStat> top, StorageFileStat item)
        {
            int i = top.FindIndex(f => item.Bytes > f.Bytes);
            if (i < 0) top.Add(item);
            else top.Insert(i, item);
        }

        /// <summary>Premier segment du chemin relatif (dossier de premier niveau, ou "/" pour la racine).</summary>
        private static string FirstSegment(string relative)
        {
            int slash = relative.IndexOf('/');
            return slash < 0 ? "/" : relative[..slash];
        }
    }
}
