using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Admin
{
    /// <summary>
    /// Couvre le scan disque mémoïsé de <see cref="StorageStatsService"/> :
    /// agrégats (total, dossiers, extensions, top fichiers), cache/recalcul,
    /// énumération d'images paginée et défenses anti-path-traversal.
    /// Chaque test opère sur un wwwroot temporaire isolé, nettoyé en Dispose.
    /// </summary>
    public sealed class StorageStatsServiceTests : IDisposable
    {
        private readonly string _root;

        public StorageStatsServiceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), $"storage-stats-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_root);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
            catch { /* best-effort cleanup */ }
        }

        // ----------------------------- Helpers -----------------------------

        private void WriteFile(string relative, int bytes)
        {
            string full = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, new byte[bytes]);
        }

        private StorageStatsService NewService(IHttpContextAccessor? accessor = null, string? rootOverride = null)
        {
            FakeEnv env = new(rootOverride ?? _root);
            IMemoryCache cache = new MemoryCache(new MemoryCacheOptions());
            return new StorageStatsService(env, cache, accessor ?? new HttpContextAccessor());
        }

        private static IHttpContextAccessor AccessorWith(string scheme, string host, string pathBase = "")
        {
            DefaultHttpContext ctx = new();
            ctx.Request.Scheme = scheme;
            ctx.Request.Host = new HostString(host);
            if (pathBase.Length > 0) ctx.Request.PathBase = pathBase;
            return new HttpContextAccessor { HttpContext = ctx };
        }

        // ----------------------------- Scan / agrégats -----------------------------

        [Fact]
        public async Task GetAsync_EmptyRoot_ReturnsZeroStats()
        {
            StorageStats stats = await NewService().GetAsync();

            Assert.Equal(0, stats.TotalBytes);
            Assert.Equal(0, stats.TotalFiles);
            Assert.Empty(stats.Folders);
            Assert.Empty(stats.Extensions);
            Assert.Empty(stats.TopFiles);
            Assert.False(stats.FromCache);
        }

        [Fact]
        public async Task GetAsync_MissingRoot_ReturnsZeroStats()
        {
            string missing = Path.Combine(_root, "does-not-exist");
            StorageStats stats = await NewService(rootOverride: missing).GetAsync();

            Assert.Equal(0, stats.TotalFiles);
            Assert.Empty(stats.Folders);
        }

        [Fact]
        public async Task GetAsync_AggregatesByFolderExtensionAndTotal()
        {
            WriteFile("uploads/a.png", 100);
            WriteFile("uploads/sub/b.png", 50);
            WriteFile("docs/c.txt", 30);
            WriteFile("root.jpg", 10); // racine -> dossier "/"

            StorageStats stats = await NewService().GetAsync();

            Assert.Equal(190, stats.TotalBytes);
            Assert.Equal(4, stats.TotalFiles);

            StorageFolderStat uploads = Assert.Single(stats.Folders, f => f.Path == "uploads");
            Assert.Equal(150, uploads.Bytes);
            Assert.Equal(2, uploads.Files);

            Assert.Single(stats.Folders, f => f.Path == "docs");
            Assert.Single(stats.Folders, f => f.Path == "/");

            StorageExtensionStat png = Assert.Single(stats.Extensions, e => e.Extension == "png");
            Assert.Equal(150, png.Bytes);
            Assert.Equal(2, png.Files);
            Assert.Single(stats.Extensions, e => e.Extension == "txt");
            Assert.Single(stats.Extensions, e => e.Extension == "jpg");

            // Tri descendant par poids.
            Assert.True(stats.Folders[0].Bytes >= stats.Folders[^1].Bytes);
            Assert.True(stats.Extensions[0].Bytes >= stats.Extensions[^1].Bytes);
        }

        [Fact]
        public async Task GetAsync_TopFiles_OrderedDescendingAndCappedAt20()
        {
            for (int i = 0; i < 25; i++)
                WriteFile($"uploads/f{i:D2}.bin", (i + 1) * 10);

            StorageStats stats = await NewService().GetAsync();

            Assert.Equal(20, stats.TopFiles.Count);
            // Le plus gros (250) en tête, ordre strictement décroissant.
            Assert.Equal(250, stats.TopFiles[0].Bytes);
            for (int i = 1; i < stats.TopFiles.Count; i++)
                Assert.True(stats.TopFiles[i - 1].Bytes >= stats.TopFiles[i].Bytes);
            // Les petits fichiers (sous le seuil du top 20) sont exclus.
            Assert.DoesNotContain(stats.TopFiles, f => f.Bytes == 10);
        }

        [Fact]
        public async Task GetAsync_FileWithoutExtension_BucketedUnderEmptyKey()
        {
            WriteFile("uploads/README", 5);

            StorageStats stats = await NewService().GetAsync();

            Assert.Single(stats.Extensions, e => e.Extension == string.Empty);
        }

        // ----------------------------- Cache / recalcul -----------------------------

        [Fact]
        public async Task GetAsync_SecondCall_ReturnsFromCache()
        {
            WriteFile("uploads/a.png", 100);
            StorageStatsService svc = NewService();

            StorageStats first = await svc.GetAsync();
            Assert.False(first.FromCache);

            // Ajout après mise en cache : ignoré tant que le cache est valide.
            WriteFile("uploads/b.png", 999);
            StorageStats second = await svc.GetAsync();

            Assert.True(second.FromCache);
            Assert.Equal(first.TotalBytes, second.TotalBytes);
        }

        [Fact]
        public async Task RecalculateAsync_ColdCache_ComputesFreshAndCaches()
        {
            WriteFile("uploads/a.png", 100);
            WriteFile("uploads/b.png", 200);
            StorageStatsService svc = NewService();

            StorageStats recalculated = await svc.RecalculateAsync();

            Assert.False(recalculated.FromCache);
            Assert.Equal(300, recalculated.TotalBytes);
            Assert.Equal(2, recalculated.TotalFiles);

            // Le résultat est mémoïsé : le GetAsync suivant ressort du cache.
            StorageStats cached = await svc.GetAsync();
            Assert.True(cached.FromCache);
            Assert.Equal(300, cached.TotalBytes);
        }

        [Fact]
        public async Task RecalculateAsync_WarmCache_IgnoresCacheAndRescansDisk()
        {
            WriteFile("uploads/a.png", 100);
            WriteFile("uploads/b.png", 200);
            StorageStatsService svc = NewService();

            // Premier scan -> peuple le cache (TTL non expiré).
            StorageStats first = await svc.GetAsync();
            Assert.Equal(300, first.TotalBytes);
            Assert.Equal(2, first.TotalFiles);

            // Mutation disque : on vide le contenu de uploads.
            Directory.Delete(Path.Combine(_root, "uploads"), recursive: true);

            // Recalcul forcé : doit rescanner et refléter la suppression, PAS ressortir du cache.
            StorageStats recalculated = await svc.RecalculateAsync();
            Assert.False(recalculated.FromCache);
            Assert.Equal(0, recalculated.TotalBytes);
            Assert.Equal(0, recalculated.TotalFiles);

            // Le nouveau résultat remplace l'ancien en cache.
            StorageStats afterCache = await svc.GetAsync();
            Assert.True(afterCache.FromCache);
            Assert.Equal(0, afterCache.TotalFiles);
        }

        // ----------------------------- ListImagesAsync -----------------------------

        [Fact]
        public async Task ListImages_ReturnsImagesWithAbsoluteUrl_OrderedByModifiedDesc()
        {
            WriteFile("uploads/old.png", 10);
            WriteFile("uploads/new.png", 20);
            // Force des dates distinctes.
            File.SetLastWriteTimeUtc(Path.Combine(_root, "uploads", "old.png"), DateTime.UtcNow.AddHours(-2));
            File.SetLastWriteTimeUtc(Path.Combine(_root, "uploads", "new.png"), DateTime.UtcNow);

            StorageStatsService svc = NewService(AccessorWith("https", "cdn.test", "/base"));

            PagedResult<StorageImageItem>? page = await svc.ListImagesAsync("uploads", 1, 24);

            Assert.NotNull(page);
            Assert.Equal(2, page!.Total);
            Assert.Equal("uploads/new.png", page.Items[0].RelativePath);
            Assert.Equal("https://cdn.test/base/uploads/new.png", page.Items[0].Url);
        }

        [Fact]
        public async Task ListImages_FiltersNonImageExtensions()
        {
            WriteFile("uploads/a.png", 10);
            WriteFile("uploads/note.txt", 10);

            PagedResult<StorageImageItem>? page = await NewService().ListImagesAsync("uploads", 1, 24);

            Assert.NotNull(page);
            Assert.Equal(1, page!.Total);
            Assert.Equal("uploads/a.png", page.Items[0].RelativePath);
        }

        [Fact]
        public async Task ListImages_ExcludesMessageMedia()
        {
            WriteFile("uploads/messages/secret.png", 10);
            WriteFile("uploads/public.png", 10);

            PagedResult<StorageImageItem>? page = await NewService().ListImagesAsync(null, 1, 24);

            Assert.NotNull(page);
            Assert.Equal(1, page!.Total);
            Assert.Equal("uploads/public.png", page.Items[0].RelativePath);
        }

        [Fact]
        public async Task ListImages_Pagination_RespectsPageAndPageSize()
        {
            for (int i = 0; i < 5; i++)
            {
                WriteFile($"uploads/img{i}.png", 10);
                File.SetLastWriteTimeUtc(Path.Combine(_root, "uploads", $"img{i}.png"), DateTime.UtcNow.AddMinutes(i));
            }

            PagedResult<StorageImageItem>? page2 = await NewService().ListImagesAsync("uploads", 2, 2);

            Assert.NotNull(page2);
            Assert.Equal(5, page2!.Total);
            Assert.Equal(2, page2.Items.Count);
            Assert.Equal(2, page2.Limit);
            Assert.Equal(2, page2.Offset);
        }

        [Fact]
        public async Task ListImages_NonexistentSubfolder_ReturnsEmptyPage()
        {
            PagedResult<StorageImageItem>? page = await NewService().ListImagesAsync("uploads/nope", 1, 24);

            Assert.NotNull(page);
            Assert.Equal(0, page!.Total);
            Assert.Empty(page.Items);
        }

        [Theory]
        [InlineData("../etc")]
        [InlineData("uploads/../../escape")]
        [InlineData("foo/../../../bar")]
        public async Task ListImages_PathTraversalAttempts_ReturnNull(string folder)
        {
            PagedResult<StorageImageItem>? page = await NewService().ListImagesAsync(folder, 1, 24);
            Assert.Null(page);
        }

        [Fact]
        public async Task ListImages_WindowsDriveRootedPath_ReturnsNull()
        {
            // Path.IsPathRooted("C:\\x") = true sur Windows -> rejeté.
            string rooted = OperatingSystem.IsWindows() ? "C:\\windows" : "/etc";
            PagedResult<StorageImageItem>? page = await NewService().ListImagesAsync(rooted, 1, 24);
            Assert.Null(page);
        }

        [Fact]
        public async Task ListImages_NegativePageAndPageSize_AreClampedToDefaults()
        {
            WriteFile("uploads/a.png", 10);

            PagedResult<StorageImageItem>? page = await NewService().ListImagesAsync("uploads", -5, -10);

            Assert.NotNull(page);
            Assert.Equal(24, page!.Limit); // DefaultPageSize
            Assert.Equal(0, page.Offset);  // page clampée à 1
        }

        [Fact]
        public async Task ListImages_PageSizeAboveMax_IsCappedAt100()
        {
            WriteFile("uploads/a.png", 10);

            PagedResult<StorageImageItem>? page = await NewService().ListImagesAsync("uploads", 1, 5000);

            Assert.NotNull(page);
            Assert.Equal(100, page!.Limit);
        }

        [Fact]
        public async Task ListImages_NoHttpContext_BuildsEmptyBaseUrl()
        {
            WriteFile("uploads/a.png", 10);

            PagedResult<StorageImageItem>? page =
                await NewService(new HttpContextAccessor { HttpContext = null }).ListImagesAsync("uploads", 1, 24);

            Assert.NotNull(page);
            Assert.Equal("/uploads/a.png", page!.Items[0].Url);
        }

        // ----------------------------- BrowseAsync : path-traversal exhaustif -----------------------------

        [Theory]
        [InlineData("..")]
        [InlineData("../etc")]
        [InlineData("uploads/../../escape")]
        [InlineData("uploads/..\\..\\escape")]      // séparateurs mixtes Windows
        [InlineData("foo/../../../bar")]
        [InlineData("a/b/../../../c")]
        [InlineData("./../secret")]
        public async Task Browse_PathTraversalAttempts_ReturnNull(string path)
        {
            StorageBrowseResult? result = await NewService().BrowseAsync(path, "name", false, 1, 50);
            Assert.Null(result);
        }

        [Fact]
        public async Task Browse_RootedPaths_ReturnNull()
        {
            string winRoot = "C:\\windows\\system32";
            string nixRoot = "/etc/passwd";

            Assert.Null(await NewService().BrowseAsync(winRoot, "name", false, 1, 50));
            Assert.Null(await NewService().BrowseAsync(nixRoot, "name", false, 1, 50));
        }

        [Fact]
        public async Task Browse_SiblingPrefixOfRoot_IsRejected()
        {
            // Un dossier frère "wwwrootX" ne doit jamais passer pour un descendant de "wwwroot".
            string sibling = _root + "X";
            Directory.CreateDirectory(sibling);
            try
            {
                // Tentative via remontée vers le frère : doit échouer (".." rejeté en amont).
                Assert.Null(await NewService().BrowseAsync("../" + Path.GetFileName(sibling), "name", false, 1, 50));
            }
            finally { try { Directory.Delete(sibling, true); } catch { } }
        }

        // ----------------------------- BrowseAsync : listing / tri / pagination -----------------------------

        [Fact]
        public async Task Browse_Root_ListsDirsBeforeFiles_WithBreadcrumb()
        {
            WriteFile("uploads/a.png", 10);
            WriteFile("public/b.txt", 10);
            WriteFile("root.bin", 10);

            StorageBrowseResult? result = await NewService().BrowseAsync(null, "name", false, 1, 50);

            Assert.NotNull(result);
            Assert.Equal(string.Empty, result!.CurrentPath);
            // Racine : 2 dossiers (uploads, public) + 1 fichier (root.bin).
            Assert.Equal(3, result.TotalCount);
            // Dossiers d'abord.
            Assert.True(result.Items[0].IsDir);
            Assert.True(result.Items[1].IsDir);
            Assert.False(result.Items[2].IsDir);
            // Fil d'Ariane racine.
            StorageBreadcrumb crumb = Assert.Single(result.Breadcrumbs);
            Assert.Equal("wwwroot", crumb.Name);
            Assert.Equal(string.Empty, crumb.Path);
        }

        [Fact]
        public async Task Browse_Subfolder_RelativePathsAndBreadcrumbsCumulate()
        {
            WriteFile("uploads/forum/img.png", 10);
            WriteFile("uploads/note.txt", 10);

            StorageBrowseResult? result = await NewService().BrowseAsync("uploads", "name", false, 1, 50);

            Assert.NotNull(result);
            Assert.Equal("uploads", result!.CurrentPath);

            StorageBrowseEntry forum = Assert.Single(result.Items, e => e.IsDir);
            Assert.Equal("forum", forum.Name);
            Assert.Equal("uploads/forum", forum.RelativePath);
            Assert.Null(forum.Ext);
            Assert.Equal(0, forum.Bytes);

            StorageBrowseEntry note = Assert.Single(result.Items, e => !e.IsDir);
            Assert.Equal("uploads/note.txt", note.RelativePath);
            Assert.Equal("txt", note.Ext);

            // Breadcrumbs : wwwroot -> uploads
            Assert.Equal(2, result.Breadcrumbs.Count);
            Assert.Equal("wwwroot", result.Breadcrumbs[0].Name);
            Assert.Equal(string.Empty, result.Breadcrumbs[0].Path);
            Assert.Equal("uploads", result.Breadcrumbs[1].Name);
            Assert.Equal("uploads", result.Breadcrumbs[1].Path);
        }

        [Fact]
        public async Task Browse_SortBySizeDesc_OrdersFilesByBytesAfterDirs()
        {
            WriteFile("uploads/small.bin", 10);
            WriteFile("uploads/big.bin", 100);
            WriteFile("uploads/sub/x.bin", 10);

            StorageBrowseResult? result = await NewService().BrowseAsync("uploads", "size", true, 1, 50);

            Assert.NotNull(result);
            // Dossier 'sub' d'abord, puis fichiers par taille décroissante.
            Assert.True(result!.Items[0].IsDir);
            StorageBrowseEntry[] files = result.Items.Where(e => !e.IsDir).ToArray();
            Assert.Equal("big.bin", files[0].Name);
            Assert.Equal("small.bin", files[1].Name);
        }

        [Fact]
        public async Task Browse_SortByDateAsc_OrdersByLastModified()
        {
            WriteFile("uploads/older.bin", 10);
            WriteFile("uploads/newer.bin", 10);
            File.SetLastWriteTimeUtc(Path.Combine(_root, "uploads", "older.bin"), DateTime.UtcNow.AddHours(-1));
            File.SetLastWriteTimeUtc(Path.Combine(_root, "uploads", "newer.bin"), DateTime.UtcNow);

            StorageBrowseResult? result = await NewService().BrowseAsync("uploads", "date", false, 1, 50);

            Assert.NotNull(result);
            StorageBrowseEntry[] files = result!.Items.Where(e => !e.IsDir).ToArray();
            Assert.Equal("older.bin", files[0].Name);
            Assert.Equal("newer.bin", files[1].Name);
        }

        [Fact]
        public async Task Browse_Pagination_RespectsPageAndPageSize()
        {
            for (int i = 0; i < 5; i++)
                WriteFile($"uploads/f{i}.bin", 10);

            StorageBrowseResult? page2 = await NewService().BrowseAsync("uploads", "name", false, 2, 2);

            Assert.NotNull(page2);
            Assert.Equal(5, page2!.TotalCount);
            Assert.Equal(2, page2.Items.Count);
        }

        [Fact]
        public async Task Browse_PageSizeAboveMax_IsCappedAt200()
        {
            for (int i = 0; i < 3; i++)
                WriteFile($"uploads/f{i}.bin", 10);

            // pageSize énorme : ne lève pas, renvoie tout le dossier (borne interne 200).
            StorageBrowseResult? result = await NewService().BrowseAsync("uploads", "name", false, 1, 100000);

            Assert.NotNull(result);
            Assert.Equal(3, result!.TotalCount);
            Assert.Equal(3, result.Items.Count);
        }

        [Fact]
        public async Task Browse_NonexistentDir_ReturnsNull()
        {
            StorageBrowseResult? result = await NewService().BrowseAsync("uploads/nope", "name", false, 1, 50);
            Assert.Null(result);
        }

        // ----------------------------- Exclusion du build front (pvzf-modding) -----------------------------

        [Fact]
        public async Task GetAsync_FrontBuildFolder_IsExcludedFromScan()
        {
            WriteFile("pvzf-modding/index.html", 100);
            WriteFile("pvzf-modding/assets/app.js", 200);
            WriteFile("uploads/a.png", 50);

            StorageStats stats = await NewService().GetAsync();

            Assert.Equal(50, stats.TotalBytes);
            Assert.Equal(1, stats.TotalFiles);
            Assert.DoesNotContain(stats.Folders, f => f.Path == "pvzf-modding");
            Assert.DoesNotContain(stats.TopFiles, f => f.Path.StartsWith("pvzf-modding/"));
        }

        [Fact]
        public async Task Browse_Root_HidesFrontBuildFolder()
        {
            WriteFile("pvzf-modding/index.html", 10);
            WriteFile("uploads/a.png", 10);

            StorageBrowseResult? result = await NewService().BrowseAsync(null, "name", false, 1, 50);

            Assert.NotNull(result);
            Assert.Single(result!.Items);
            Assert.Equal("uploads", result.Items[0].Name);
        }

        [Theory]
        [InlineData("pvzf-modding")]
        [InlineData("pvzf-modding/assets")]
        [InlineData("PVZF-MODDING")] // insensible à la casse
        public async Task Browse_FrontBuildFolder_IsRejected(string path)
        {
            WriteFile("pvzf-modding/assets/app.js", 10);

            StorageBrowseResult? result = await NewService().BrowseAsync(path, "name", false, 1, 50);

            Assert.Null(result);
        }

        [Fact]
        public async Task ListImages_FrontBuildFolder_IsRejectedAndExcludedFromRoot()
        {
            WriteFile("pvzf-modding/assets/logo.png", 10);
            WriteFile("uploads/a.png", 10);

            StorageStatsService service = NewService(AccessorWith("https", "api.example.com"));

            Assert.Null(await service.ListImagesAsync("pvzf-modding", 1, 24));

            PagedResult<StorageImageItem>? root = await service.ListImagesAsync(null, 1, 24);
            Assert.NotNull(root);
            StorageImageItem only = Assert.Single(root!.Items);
            Assert.Equal("uploads/a.png", only.RelativePath);
        }

        [Fact]
        public void TryResolveFile_FrontBuildFile_IsRejected()
        {
            WriteFile("pvzf-modding/index.html", 10);

            Assert.False(NewService().TryResolveFile("pvzf-modding/index.html", out _));
        }

        // ----------------------------- TryResolveFile -----------------------------

        [Fact]
        public void ResolveFile_ExistingFile_ReturnsMimeAndBytes()
        {
            WriteFile("uploads/data.json", 42);

            bool ok = NewService().TryResolveFile("uploads/data.json", out StorageFileResolved file);

            Assert.True(ok);
            Assert.Equal("data.json", file.FileName);
            Assert.Equal(42, file.Bytes);
            Assert.Equal("application/json", file.ContentType);
            Assert.True(File.Exists(file.FullPath));
        }

        [Fact]
        public void ResolveFile_UnknownExtension_FallsBackToOctetStream()
        {
            WriteFile("uploads/blob.weirdext", 5);

            bool ok = NewService().TryResolveFile("uploads/blob.weirdext", out StorageFileResolved file);

            Assert.True(ok);
            Assert.Equal("application/octet-stream", file.ContentType);
        }

        [Fact]
        public void ResolveFile_Directory_ReturnsFalse()
        {
            WriteFile("uploads/a.png", 10); // crée le dossier uploads

            Assert.False(NewService().TryResolveFile("uploads", out _));
        }

        [Fact]
        public void ResolveFile_Nonexistent_ReturnsFalse()
        {
            Assert.False(NewService().TryResolveFile("uploads/ghost.bin", out _));
        }

        [Fact]
        public void ResolveFile_EmptyPath_ReturnsFalse()
        {
            Assert.False(NewService().TryResolveFile(string.Empty, out _));
            Assert.False(NewService().TryResolveFile(null, out _));
        }

        [Theory]
        [InlineData("../secret.txt")]
        [InlineData("uploads/../../escape.txt")]
        [InlineData("uploads\\..\\..\\escape.txt")]
        public void ResolveFile_PathTraversalAttempts_ReturnFalse(string path)
        {
            Assert.False(NewService().TryResolveFile(path, out _));
        }

        [Fact]
        public void ResolveFile_RootedPath_ReturnsFalse()
        {
            string rooted = OperatingSystem.IsWindows() ? "C:\\windows\\win.ini" : "/etc/passwd";
            Assert.False(NewService().TryResolveFile(rooted, out _));
        }

        // ----------------------------- GetUserStorageAsync (feature 40) -----------------------------

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public async Task UserStorage_NonPositiveUserId_ReturnsNull(int userId)
        {
            Assert.Null(await NewService().GetUserStorageAsync(userId));
        }

        [Fact]
        public async Task UserStorage_NoFolderForUser_ReturnsNull()
        {
            Assert.Null(await NewService().GetUserStorageAsync(42));
        }

        [Fact]
        public async Task UserStorage_AggregatesPerCategory_OrderedByBytesDesc()
        {
            WriteFile("uploads/users/7/avatar/pp.png", 10);
            WriteFile("uploads/users/7/forum/a.png", 100);
            WriteFile("uploads/users/7/forum/b.png", 50);
            WriteFile("uploads/users/8/forum/other.png", 999); // autre utilisateur : exclu

            UserStorageStat? stat = await NewService().GetUserStorageAsync(7);

            Assert.NotNull(stat);
            Assert.Equal(7, stat!.UserId);
            Assert.Equal(160, stat.TotalBytes);
            Assert.Equal(3, stat.TotalFiles);

            // Catégories = premier segment sous uploads/users/7, triées par poids décroissant.
            Assert.Equal(2, stat.Categories.Count);
            Assert.Equal("forum", stat.Categories[0].Path);
            Assert.Equal(150, stat.Categories[0].Bytes);
            Assert.Equal(2, stat.Categories[0].Files);
            Assert.Equal("avatar", stat.Categories[1].Path);
            Assert.Equal(10, stat.Categories[1].Bytes);
        }

        [Fact]
        public void InlinePreviewMaxBytes_IsBoundedAt512Ko()
        {
            Assert.Equal(512 * 1024, NewService().InlinePreviewMaxBytes);
        }

        private sealed class FakeEnv : IWebHostEnvironment
        {
            public FakeEnv(string webRoot)
            {
                WebRootPath = webRoot;
                ContentRootPath = webRoot;
            }

            public string WebRootPath { get; set; }
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; }
            public string EnvironmentName { get; set; } = "Development";
        }
    }
}
