using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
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
        private const int DefaultPageSize = 24;
        private const int MaxPageSize = 100;

        // Explorateur de fichiers (feature 38).
        private const int BrowseDefaultPageSize = 50;
        private const int BrowseMaxPageSize = 200;
        private const long InlinePreviewMaxBytesValue = 512 * 1024;

        private static readonly FileExtensionContentTypeProvider MimeProvider = new();

        private static readonly HashSet<string> ImageExtensions =
            new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

        // Médias de message : stockés sous wwwroot mais NON servis statiquement (accès via l'endpoint
        // gaté GET /api/messages/media/...). On les exclut de la visualisation : leurs URL statiques
        // ne sont pas exploitables, et ils relèvent de la modération MP (panneau dédié, gaté).
        // Couvre l'ancien schéma (uploads/messages/...) ET le schéma par utilisateur
        // (uploads/users/{id}/messages/..., feature 40).
        private static readonly string MessageMediaPrefix =
            "uploads/messages".Replace('/', Path.DirectorySeparatorChar);

        private static readonly System.Text.RegularExpressions.Regex UserScopedMessageMedia =
            new(@"^uploads/users/\d+/messages/",
                System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Build front Angular déployé sous wwwroot en prod : hors périmètre du stockage
        // applicatif. Exclu partout (scan stats, explorateur, galerie, téléchargement).
        private static readonly HashSet<string> ExcludedRootFolders =
            new(StringComparer.OrdinalIgnoreCase) { "pvzf-modding" };

        /// <summary>Vrai si le premier segment du chemin relatif (web, '/') est un dossier exclu.</summary>
        private static bool IsExcludedRoot(string relativeWeb)
        {
            int slash = relativeWeb.IndexOf('/');
            string first = slash < 0 ? relativeWeb : relativeWeb[..slash];
            return ExcludedRootFolders.Contains(first);
        }

        private readonly string _root;
        private readonly IMemoryCache _cache;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly SemaphoreSlim _gate = new(1, 1);

        public StorageStatsService(
            IWebHostEnvironment env, IMemoryCache cache, IHttpContextAccessor httpContextAccessor)
        {
            // WebRootPath peut être null si wwwroot n'existe pas encore au démarrage.
            _root = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
            _cache = cache;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task<StorageStats> GetAsync(CancellationToken ct = default)
        {
            if (_cache.TryGetValue(CacheKey, out StorageStats? cached) && cached is not null)
                return cached with { FromCache = true };

            return await ComputeAndCacheAsync(force: false, ct);
        }

        public Task<StorageStats> RecalculateAsync(CancellationToken ct = default) =>
            ComputeAndCacheAsync(force: true, ct);

        public Task<UserStorageStat?> GetUserStorageAsync(int userId, CancellationToken ct = default)
        {
            if (userId <= 0)
                return Task.FromResult<UserStorageStat?>(null);

            // Anti-path-traversal centralisé (userId est un entier, donc sûr ; on réutilise quand même
            // le garde-fou wwwroot pour la cohérence et le refus des reparse points).
            string rel = $"{UserUploadPaths.Root}/{userId}";
            if (!TryResolveSafePath(rel, out string targetFull, out _))
                return Task.FromResult<UserStorageStat?>(null);

            return Task.Run(() => ComputeUserStorage(userId, targetFull, ct), ct);
        }

        private static UserStorageStat? ComputeUserStorage(int userId, string targetFull, CancellationToken ct)
        {
            if (!Directory.Exists(targetFull))
                return null;

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            long total = 0;
            int fileCount = 0;
            var categories = new Dictionary<string, (long Bytes, int Files)>(StringComparer.OrdinalIgnoreCase);

            foreach (string path in Directory.EnumerateFiles(targetFull, "*", options))
            {
                ct.ThrowIfCancellationRequested();

                long size;
                try { size = new FileInfo(path).Length; }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                total += size;
                fileCount++;

                string relative = Path.GetRelativePath(targetFull, path).Replace('\\', '/');
                Accumulate(categories, FirstSegment(relative), size);
            }

            List<StorageFolderStat> cats = categories
                .Select(kv => new StorageFolderStat(kv.Key, kv.Value.Bytes, kv.Value.Files))
                .OrderByDescending(c => c.Bytes)
                .ToList();

            return new UserStorageStat(userId, total, fileCount, cats);
        }

        public long InlinePreviewMaxBytes => InlinePreviewMaxBytesValue;

        public Task<PagedResult<StorageImageItem>?> ListImagesAsync(
            string? folder, int page, int pageSize, CancellationToken ct = default)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);

            // Anti-path-traversal centralisé : rejette rooted / ".." / sortie de wwwroot.
            if (!TryResolveSafePath(folder, out string targetFull, out _))
                return Task.FromResult<PagedResult<StorageImageItem>?>(null);

            string rootFull = Path.GetFullPath(_root);
            string rootWithSep = EnsureTrailingSeparator(rootFull);

            // BaseUrl capturée sur le thread de requête (HttpContext indispo de façon fiable
            // dans le continuation Task.Run) : URL absolue vers le backend, cohérente avec
            // AdminModerationService. Une URL relative résoudrait contre l'origine du front.
            string baseUrl = BuildBaseUrl();
            return Task.Run(() => EnumerateImages(rootFull, rootWithSep, targetFull, baseUrl, page, pageSize, ct), ct);
        }

        /// <summary>
        /// Validation anti-path-traversal centralisée (point de sécurité n°1, feature 38).
        /// Normalise les séparateurs (Windows/Unix), accepte null/vide (= racine wwwroot),
        /// REFUSE tout chemin enraciné (<c>C:\</c>, <c>/etc</c>) et tout segment <c>..</c>,
        /// résout en absolu et vérifie que le résultat reste STRICTEMENT sous wwwroot
        /// (comparaison avec séparateur de fin pour écarter les préfixes du type "wwwrootX"),
        /// puis refuse les points de reparse (symlink/junction) sur la cible existante.
        /// </summary>
        private bool TryResolveSafePath(string? relative, out string fullPath, out string normalizedRelative)
        {
            fullPath = string.Empty;
            normalizedRelative = string.Empty;

            string raw = (relative ?? string.Empty).Replace('\\', '/').Trim();

            // Rejet du rooted AVANT le trim des '/' : sinon "/etc" devient "etc" et passe
            // pour un sous-dossier relatif. Le test lecteur Windows ("C:") est explicite car
            // Path.IsPathRooted ne le détecte pas sur Unix.
            if (raw.StartsWith('/')
                || Path.IsPathRooted(raw)
                || (raw.Length >= 2 && raw[1] == ':' && char.IsAsciiLetter(raw[0])))
            {
                return false;
            }

            string rel = raw.Trim('/');

            if (rel.Split('/').Any(seg => seg == ".."))
                return false;

            // Dossiers exclus (ex. build front servi en prod) : invisibles ET inaccessibles,
            // y compris en accès direct (browse, galerie, téléchargement de fichier).
            if (rel.Length > 0 && IsExcludedRoot(rel))
                return false;

            string rootFull = Path.GetFullPath(_root);
            string rootWithSep = EnsureTrailingSeparator(rootFull);

            string targetFull = rel.Length == 0
                ? rootFull
                : Path.GetFullPath(Path.Combine(rootFull, rel.Replace('/', Path.DirectorySeparatorChar)));

            // La cible doit être wwwroot lui-même ou un descendant strict.
            if (!string.Equals(targetFull, rootFull, StringComparison.OrdinalIgnoreCase)
                && !targetFull.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Refus des liens (symlink/junction) : une cible reparse pourrait pointer hors wwwroot.
            try
            {
                FileSystemInfo? info =
                    Directory.Exists(targetFull) ? new DirectoryInfo(targetFull)
                    : File.Exists(targetFull) ? new FileInfo(targetFull)
                    : null;

                if (info != null && info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    return false;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }

            fullPath = targetFull;
            normalizedRelative = rel;
            return true;
        }

        public Task<StorageBrowseResult?> BrowseAsync(
            string? path, string? sortBy, bool desc, int page, int pageSize, CancellationToken ct = default)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize <= 0 ? BrowseDefaultPageSize : Math.Min(pageSize, BrowseMaxPageSize);

            if (!TryResolveSafePath(path, out string targetFull, out string normalizedRelative))
                return Task.FromResult<StorageBrowseResult?>(null);

            return Task.Run(() => Browse(targetFull, normalizedRelative, sortBy, desc, page, pageSize, ct), ct);
        }

        private StorageBrowseResult? Browse(
            string targetFull, string normalizedRelative, string? sortBy, bool desc, int page, int pageSize, CancellationToken ct)
        {
            if (!Directory.Exists(targetFull))
                return null;

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = false,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            var entries = new List<StorageBrowseEntry>();
            string prefix = normalizedRelative.Length == 0 ? string.Empty : normalizedRelative + "/";

            foreach (string dir in Directory.EnumerateDirectories(targetFull, "*", options))
            {
                ct.ThrowIfCancellationRequested();
                DirectoryInfo di;
                try { di = new DirectoryInfo(dir); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                if (IsExcludedRoot(prefix + di.Name))
                    continue;

                entries.Add(new StorageBrowseEntry(
                    di.Name, prefix + di.Name, IsDir: true, Bytes: 0, di.LastWriteTimeUtc, Ext: null));
            }

            foreach (string file in Directory.EnumerateFiles(targetFull, "*", options))
            {
                ct.ThrowIfCancellationRequested();
                FileInfo fi;
                try { fi = new FileInfo(file); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                string ext = Path.GetExtension(fi.Name).TrimStart('.').ToLowerInvariant();
                entries.Add(new StorageBrowseEntry(
                    fi.Name, prefix + fi.Name, IsDir: false, fi.Length, fi.LastWriteTimeUtc, ext));
            }

            int total = entries.Count;

            // Tri : dossiers toujours avant fichiers, puis selon le critère demandé.
            IOrderedEnumerable<StorageBrowseEntry> ordered = entries
                .OrderByDescending(e => e.IsDir);

            ordered = (sortBy?.Trim().ToLowerInvariant()) switch
            {
                "size" => desc
                    ? ordered.ThenByDescending(e => e.Bytes)
                    : ordered.ThenBy(e => e.Bytes),
                "date" => desc
                    ? ordered.ThenByDescending(e => e.LastModifiedUtc)
                    : ordered.ThenBy(e => e.LastModifiedUtc),
                _ => desc
                    ? ordered.ThenByDescending(e => e.Name, StringComparer.OrdinalIgnoreCase)
                    : ordered.ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase),
            };

            List<StorageBrowseEntry> items = ordered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new StorageBrowseResult(items, total, normalizedRelative, BuildBreadcrumbs(normalizedRelative));
        }

        /// <summary>Fil d'Ariane : racine "wwwroot" (Path vide) puis un maillon par segment cumulé.</summary>
        private static IReadOnlyList<StorageBreadcrumb> BuildBreadcrumbs(string normalizedRelative)
        {
            var crumbs = new List<StorageBreadcrumb> { new("wwwroot", string.Empty) };
            if (normalizedRelative.Length == 0)
                return crumbs;

            string cumulative = string.Empty;
            foreach (string segment in normalizedRelative.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                cumulative = cumulative.Length == 0 ? segment : cumulative + "/" + segment;
                crumbs.Add(new StorageBreadcrumb(segment, cumulative));
            }
            return crumbs;
        }

        public bool TryResolveFile(string? relativePath, out StorageFileResolved resolved)
        {
            resolved = default!;

            if (!TryResolveSafePath(relativePath, out string fullPath, out string normalizedRelative))
                return false;

            // Doit désigner un FICHIER existant (pas un dossier, pas la racine).
            if (normalizedRelative.Length == 0 || !File.Exists(fullPath))
                return false;

            long bytes;
            try { bytes = new FileInfo(fullPath).Length; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }

            if (!MimeProvider.TryGetContentType(fullPath, out string? contentType) || contentType is null)
                contentType = "application/octet-stream";

            resolved = new StorageFileResolved(fullPath, Path.GetFileName(fullPath), contentType, bytes);
            return true;
        }

        private PagedResult<StorageImageItem>? EnumerateImages(
            string rootFull, string rootWithSep, string targetFull, string baseUrl, int page, int pageSize, CancellationToken ct)
        {
            if (!Directory.Exists(targetFull))
                return new PagedResult<StorageImageItem>(Array.Empty<StorageImageItem>(), 0, pageSize, (page - 1) * pageSize);

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            var all = new List<StorageImageItem>();
            foreach (string path in Directory.EnumerateFiles(targetFull, "*", options))
            {
                ct.ThrowIfCancellationRequested();

                if (!ImageExtensions.Contains(Path.GetExtension(path)))
                    continue;

                string relativeOs = Path.GetRelativePath(rootFull, path);
                string relativeWeb = relativeOs.Replace('\\', '/');

                // Exclut les médias de message (non servis statiquement -> URL inexploitable),
                // ancien schéma comme schéma par utilisateur, ainsi que les dossiers exclus
                // (build front déployé en prod).
                if (relativeOs.StartsWith(MessageMediaPrefix, StringComparison.OrdinalIgnoreCase)
                    || UserScopedMessageMedia.IsMatch(relativeWeb)
                    || IsExcludedRoot(relativeWeb))
                    continue;

                FileInfo info;
                try { info = new FileInfo(path); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                all.Add(new StorageImageItem(
                    relativeWeb,
                    $"{baseUrl}/{relativeWeb}",
                    info.Length,
                    info.LastWriteTimeUtc));
            }

            int total = all.Count;
            int offset = (page - 1) * pageSize;

            List<StorageImageItem> items = all
                .OrderByDescending(i => i.LastModifiedUtc)
                .Skip(offset)
                .Take(pageSize)
                .ToList();

            return new PagedResult<StorageImageItem>(items, total, pageSize, offset);
        }

        private string BuildBaseUrl()
        {
            HttpRequest? req = _httpContextAccessor.HttpContext?.Request;
            return req == null ? string.Empty : $"{req.Scheme}://{req.Host}{req.PathBase}";
        }

        private static string EnsureTrailingSeparator(string path) =>
            path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;

        private async Task<StorageStats> ComputeAndCacheAsync(bool force, CancellationToken ct)
        {
            await _gate.WaitAsync(ct);
            try
            {
                // Recalcul forcé : on ignore le cache pour rescanner le disque (sinon une
                // suppression/ajout de fichiers ne serait pas reflété tant que le TTL court).
                // Le double-check anti-stampede ne vaut que pour les lectures concurrentes (GetAsync).
                if (!force && _cache.TryGetValue(CacheKey, out StorageStats? cached) && cached is not null)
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

                string relative = Path.GetRelativePath(_root, path).Replace('\\', '/');
                if (IsExcludedRoot(relative))
                    continue;

                long size;
                try
                {
                    size = new FileInfo(path).Length;
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                total += size;
                fileCount++;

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
