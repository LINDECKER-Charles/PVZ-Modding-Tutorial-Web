using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Stats;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace BoilerplateJWT.Tests.Admin
{
    /// <summary>
    /// Couvre <see cref="AdminStatsService"/> sur EF InMemory : KPIs overview (comptes,
    /// fenêtre online, pourcentages, base vide sans division par zéro), séries journalières
    /// (remplissage des jours à 0, bornage UTC), distributions (buckets rôles / statuts
    /// exclusifs / langues) et le branchement trafic (cache + normalisation des chemins via
    /// l'agrégat fourni par un faux <see cref="IAuditLogReader"/>).
    /// </summary>
    public sealed class AdminStatsServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly FakeStorage _storage = new(7_340_032); // 7.0 Mo
        private readonly FakeAuditReader _audit = new();
        private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());

        public AdminStatsServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"stats-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
        }

        public void Dispose()
        {
            _db.Dispose();
            _cache.Dispose();
            GC.SuppressFinalize(this);
        }

        private AdminStatsService NewService() => new(_db, _storage, _audit, _cache);

        // ----------------------------- Helpers de seed -----------------------------

        private static int _seq = 100;

        private User AddUser(
            string role = Roles.User,
            bool verified = false,
            DateTime? frozenAt = null,
            DateTime? lastSeen = null,
            DateTime? createdAt = null,
            string lang = "en")
        {
            int id = ++_seq;
            User u = new()
            {
                Id = id,
                Email = $"u{id}@t",
                Slug = $"u{id}",
                Username = $"u{id}",
                Password = "x",
                Role = role,
                IsVerified = verified,
                FrozenAt = frozenAt,
                LastSeenAt = lastSeen,
                PreferredLanguage = lang,
                CreatedAt = createdAt ?? DateTime.UtcNow.AddDays(-100),
            };
            _db.Users.Add(u);
            return u;
        }

        private void AddTopic(DateTime createdAt, bool deleted = false, TopicStatus status = TopicStatus.Published)
        {
            _db.Topics.Add(new Topic
            {
                Slug = $"t-{Guid.NewGuid():N}", Title = "T", Type = TopicType.Question, Status = status,
                Language = "en", BodyMarkdown = "b", AuthorId = 1, IsDeleted = deleted,
                CreatedAt = createdAt, LastActivityAt = createdAt,
            });
        }

        private void AddComment(DateTime createdAt, bool deleted = false)
        {
            _db.Comments.Add(new Comment
            {
                TopicId = 1, AuthorId = 1, BodyMarkdown = "c", IsDeleted = deleted, CreatedAt = createdAt,
            });
        }

        private void AddReport(DateTime createdAt, ReportStatus status = ReportStatus.Open, DateTime? resolvedAt = null)
        {
            _db.Reports.Add(new Report
            {
                ReporterUserId = 1, TargetType = ReportTargetType.Topic, TargetId = 1, Reason = "r",
                Status = status, CreatedAt = createdAt, ResolvedAt = resolvedAt,
            });
        }

        // ----------------------------- Overview -----------------------------

        [Fact]
        public async Task GetOverview_EmptyDb_ReturnsZeros_NoDivideByZero()
        {
            AdminOverviewStats s = await NewService().GetOverviewAsync();

            Assert.Equal(0, s.TotalUsers);
            Assert.Equal(0, s.Verified);
            Assert.Equal(0d, s.VerifiedPct);
            Assert.Equal(0d, s.BannedPct);
            Assert.Equal(0, s.Topics);
            Assert.Equal(0, s.OnlineNow);
            Assert.Equal(7.0, s.StorageMo);
        }

        [Fact]
        public async Task GetOverview_ComputesKpisAndPercentages()
        {
            DateTime now = DateTime.UtcNow;

            AddUser(verified: true, lastSeen: now.AddMinutes(-1), createdAt: now.AddDays(-2));   // verified, online, new
            AddUser(verified: true, createdAt: now.AddDays(-200));                                // verified, old
            AddUser(Roles.Banned, createdAt: now.AddDays(-10));                                   // banned
            AddUser(Roles.User, frozenAt: now.AddDays(-1));                                       // frozen
            AddUser(Roles.Moddeur);                                                                // moddeur
            AddUser(Roles.Admin);                                                                  // staff
            AddUser(Roles.SuperAdmin, lastSeen: now.AddMinutes(-10));                              // staff, offline (>5min)

            AddTopic(now, status: TopicStatus.Published);
            AddTopic(now, status: TopicStatus.Draft);      // not counted
            AddTopic(now, deleted: true);                  // not counted
            AddComment(now);
            AddComment(now, deleted: true);                // not counted
            AddReport(now, ReportStatus.Open);
            AddReport(now, ReportStatus.Resolved, now);    // not open
            await _db.SaveChangesAsync();

            AdminOverviewStats s = await NewService().GetOverviewAsync();

            Assert.Equal(7, s.TotalUsers);
            Assert.Equal(1, s.NewUsers7d);
            Assert.Equal(2, s.Verified);
            Assert.Equal(Math.Round(2 * 100d / 7, 1), s.VerifiedPct);
            Assert.Equal(1, s.Banned);
            Assert.Equal(Math.Round(1 * 100d / 7, 1), s.BannedPct);
            Assert.Equal(1, s.Frozen);
            Assert.Equal(2, s.Staff);
            Assert.Equal(1, s.Moddeurs);
            Assert.Equal(1, s.OnlineNow);
            Assert.Equal(1, s.Topics);
            Assert.Equal(1, s.Comments);
            Assert.Equal(1, s.ReportsOpen);
            Assert.Equal(7.0, s.StorageMo);
        }

        [Fact]
        public async Task GetOverview_FrozenExcludesBanned()
        {
            // Un compte banni ET FrozenAt!=null ne doit compter QUE comme banni (exclusivité).
            AddUser(Roles.Banned, frozenAt: DateTime.UtcNow.AddDays(-1));
            await _db.SaveChangesAsync();

            AdminOverviewStats s = await NewService().GetOverviewAsync();

            Assert.Equal(1, s.Banned);
            Assert.Equal(0, s.Frozen);
        }

        // ----------------------------- Séries -----------------------------

        [Fact]
        public async Task GetSignups_FillsZeroDays_AndBoundsWindow()
        {
            DateTime now = DateTime.UtcNow;
            AddUser(createdAt: now);                 // aujourd'hui
            AddUser(createdAt: now.AddDays(-3));     // dans la fenêtre
            AddUser(createdAt: now.AddDays(-3));     // même jour
            AddUser(createdAt: now.AddDays(-40));    // hors fenêtre 7j
            await _db.SaveChangesAsync();

            IReadOnlyList<DailyCount> series = await NewService().GetSignupsAsync(7);

            Assert.Equal(7, series.Count);                                  // un point par jour, trous remplis
            Assert.All(series, p => Assert.True(p.Value >= 0));
            Assert.Equal(3, series.Sum(p => p.Value));                      // 3 dans la fenêtre (40j exclu)

            DateOnly today = DateOnly.FromDateTime(now);
            Assert.Equal(today, series[^1].Day);                           // dernier point = aujourd'hui
            Assert.Equal(today.AddDays(-6), series[0].Day);                // premier = today-6
            Assert.Equal(1, series.Single(p => p.Day == today).Value);
            Assert.Equal(2, series.Single(p => p.Day == today.AddDays(-3)).Value);
        }

        [Fact]
        public async Task GetContentTrend_SeparatesTopicsAndComments()
        {
            DateTime now = DateTime.UtcNow;
            AddTopic(now);
            AddTopic(now.AddDays(-1));
            AddTopic(now.AddDays(-1), deleted: true);    // exclu
            AddComment(now);
            AddComment(now);
            await _db.SaveChangesAsync();

            IReadOnlyList<ContentPoint> series = await NewService().GetContentTrendAsync(14);

            Assert.Equal(14, series.Count);
            DateOnly today = DateOnly.FromDateTime(now);
            Assert.Equal(1, series.Single(p => p.Day == today).Topics);
            Assert.Equal(2, series.Single(p => p.Day == today).Comments);
            Assert.Equal(1, series.Single(p => p.Day == today.AddDays(-1)).Topics);
        }

        [Fact]
        public async Task GetReportsTrend_OpenVsResolved()
        {
            DateTime now = DateTime.UtcNow;
            AddReport(now, ReportStatus.Open);
            AddReport(now.AddDays(-2), ReportStatus.Resolved, resolvedAt: now);   // créé J-2, résolu aujourd'hui
            await _db.SaveChangesAsync();

            IReadOnlyList<ReportsPoint> series = await NewService().GetReportsTrendAsync(14);

            Assert.Equal(14, series.Count);
            DateOnly today = DateOnly.FromDateTime(now);
            Assert.Equal(1, series.Single(p => p.Day == today).Open);
            Assert.Equal(1, series.Single(p => p.Day == today).Resolved);
            Assert.Equal(1, series.Single(p => p.Day == today.AddDays(-2)).Open);
            Assert.Equal(0, series.Single(p => p.Day == today.AddDays(-2)).Resolved);
        }

        // ----------------------------- Distributions -----------------------------

        [Fact]
        public async Task GetDistributions_BucketsRolesStatusesAndLanguages()
        {
            AddUser(Roles.User, lang: "fr");
            AddUser(Roles.User, lang: "fr");
            AddUser(Roles.Moderateur, lang: "en");           // -> bucket "user" (ni moddeur ni admin)
            AddUser(Roles.Moddeur, lang: "en");
            AddUser(Roles.Admin, lang: "es");
            AddUser(Roles.SuperAdmin, lang: "fr");
            AddUser(Roles.Banned, lang: "fr");
            AddUser(Roles.User, frozenAt: DateTime.UtcNow, lang: "ja");
            await _db.SaveChangesAsync();

            AdminDistributions d = await NewService().GetDistributionsAsync();

            // Rôles : user = USER(3) + MODERATEUR(1) + BANNED(1) = 5 ; moddeur = 1 ; admin = ADMIN+SUPER = 2.
            Assert.Equal(5, d.Roles.Single(s => s.Label == "user").Value);
            Assert.Equal(1, d.Roles.Single(s => s.Label == "moddeur").Value);
            Assert.Equal(2, d.Roles.Single(s => s.Label == "admin").Value);

            // Statuts exclusifs : banned=1, frozen=1, active = 8-1-1=6.
            Assert.Equal(1, d.Statuses.Single(s => s.Label == "banned").Value);
            Assert.Equal(1, d.Statuses.Single(s => s.Label == "frozen").Value);
            Assert.Equal(6, d.Statuses.Single(s => s.Label == "active").Value);

            // Langues groupées, triées par effectif desc.
            Assert.Equal(4, d.Languages.Single(s => s.Label == "fr").Value);
            Assert.Equal("fr", d.Languages[0].Label);
        }

        // ----------------------------- Trafic -----------------------------

        [Fact]
        public async Task GetTrafficByMethod_DelegatesToReader()
        {
            _audit.Result = new TrafficAggregate
            {
                Methods = new[] { ("POST", 10), ("PATCH", 3) },
                TopEndpoints = new[] { ("POST", "/api/topics", 7) },
            };

            IReadOnlyList<MethodCount> methods = await NewService().GetTrafficByMethodAsync(30);

            Assert.Equal(2, methods.Count);
            Assert.Equal("POST", methods[0].Method);
            Assert.Equal(10, methods[0].Count);
        }

        [Fact]
        public async Task GetTopEndpoints_ReturnsNormalizedPathsFromReader()
        {
            // Le reader normalise réellement ; on valide la normalisation via son agrégat.
            _audit.Result = new TrafficAggregate
            {
                TopEndpoints = new[] { (AuditLogReader.NormalizePath("/api/users/123") == "/api/users/{id}" ? "PATCH" : "X", "/api/users/{id}", 5) },
            };

            IReadOnlyList<EndpointHit> top = await NewService().GetTopEndpointsAsync(30, 7);

            Assert.Single(top);
            Assert.Equal("/api/users/{id}", top[0].Path);
            Assert.Equal("PATCH", top[0].Method);
        }

        [Fact]
        public async Task GetTraffic_IsCached_ReaderCalledOnce()
        {
            _audit.Result = new TrafficAggregate { Methods = new[] { ("POST", 1) } };
            AdminStatsService svc = NewService();

            await svc.GetTrafficByMethodAsync(30);
            await svc.GetTopEndpointsAsync(30, 7);   // même clé days/top -> sert le cache

            Assert.Equal(1, _audit.Calls);
        }

        // ----------------------------- Fakes -----------------------------

        private sealed class FakeStorage : IStorageStatsService
        {
            private readonly long _bytes;
            public FakeStorage(long bytes) => _bytes = bytes;

            public Task<StorageStats> GetAsync(CancellationToken ct = default) =>
                Task.FromResult(new StorageStats(_bytes, 1,
                    Array.Empty<StorageFolderStat>(), Array.Empty<StorageExtensionStat>(),
                    Array.Empty<StorageFileStat>(), DateTime.UtcNow, false));

            public Task<StorageStats> RecalculateAsync(CancellationToken ct = default) => GetAsync(ct);

            public Task<UserStorageStat?> GetUserStorageAsync(int userId, CancellationToken ct = default) =>
                Task.FromResult<UserStorageStat?>(null);

            public Task<PagedResult<StorageImageItem>?> ListImagesAsync(
                string? folder, int page, int pageSize, CancellationToken ct = default) =>
                Task.FromResult<PagedResult<StorageImageItem>?>(null);

            public long InlinePreviewMaxBytes => 512 * 1024;

            public Task<StorageBrowseResult?> BrowseAsync(
                string? path, string? sortBy, bool desc, int page, int pageSize, CancellationToken ct = default) =>
                Task.FromResult<StorageBrowseResult?>(null);

            public bool TryResolveFile(string? relativePath, out StorageFileResolved resolved)
            {
                resolved = default!;
                return false;
            }
        }

        private sealed class FakeAuditReader : IAuditLogReader
        {
            public TrafficAggregate Result { get; set; } = new();
            public int Calls { get; private set; }

            public Task<AuditLogPage> QueryAsync(AuditLogQuery query, CancellationToken ct = default) =>
                Task.FromResult(new AuditLogPage());

            public Task<TrafficAggregate> AggregateTrafficAsync(int days, int topEndpoints, CancellationToken ct = default)
            {
                Calls++;
                return Task.FromResult(Result);
            }
        }
    }
}
