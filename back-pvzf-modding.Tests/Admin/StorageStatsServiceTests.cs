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
