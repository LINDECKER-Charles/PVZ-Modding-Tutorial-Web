using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Stats
{
    /// <summary>
    /// Agrégateur analytique du back-office admin (feature 35).
    ///
    /// <para><b>Fuseau :</b> la granularité « jour » de toutes les séries est l'<b>UTC</b>.
    /// Les KPIs et distributions sont calculés en base via <c>CountAsync</c> /
    /// <c>GROUP BY</c> sur colonnes scalaires (traduisibles Npgsql), jamais en chargeant
    /// les collections complètes.</para>
    ///
    /// <para><b>Piège Npgsql (déjà rencontré sur ce repo) :</b> un <c>GROUP BY</c> par date
    /// tronquée ne se traduit pas de façon fiable. Les séries journalières chargent donc
    /// uniquement les <see cref="DateTime"/> bruts sur la fenêtre bornée (14/30 j) puis
    /// regroupent en mémoire par <see cref="DateOnly"/> UTC.</para>
    ///
    /// <para><b>Statuts (exclusivité, sans recouvrement) :</b> banni = <c>Role == BANNED</c>
    /// (prioritaire) ; gelé = non banni ET <c>FrozenAt != null</c> ; actif = ni l'un ni l'autre.</para>
    /// </summary>
    public sealed class AdminStatsService : IAdminStatsService
    {
        private const int OnlineWindowMinutes = 5;
        private static readonly TimeSpan TrafficCacheTtl = TimeSpan.FromSeconds(60);

        private readonly AppDbContext _db;
        private readonly IStorageStatsService _storage;
        private readonly IAuditLogReader _auditReader;
        private readonly IMemoryCache _cache;

        public AdminStatsService(
            AppDbContext db,
            IStorageStatsService storage,
            IAuditLogReader auditReader,
            IMemoryCache cache)
        {
            _db = db;
            _storage = storage;
            _auditReader = auditReader;
            _cache = cache;
        }

        public async Task<AdminOverviewStats> GetOverviewAsync(CancellationToken ct = default)
        {
            DateTime now = DateTime.UtcNow;
            DateTime sevenDaysAgo = now.AddDays(-7);
            DateTime onlineThreshold = now.AddMinutes(-OnlineWindowMinutes);

            IQueryable<Domain.Entities.Users.User> users = _db.Users;

            int totalUsers = await users.CountAsync(ct);
            int newUsers7d = await users.CountAsync(u => u.CreatedAt >= sevenDaysAgo, ct);
            int verified = await users.CountAsync(u => u.IsVerified, ct);
            int banned = await users.CountAsync(u => u.Role == Roles.Banned, ct);
            // Gelé = non banni ET FrozenAt != null (exclusivité documentée).
            int frozen = await users.CountAsync(u => u.Role != Roles.Banned && u.FrozenAt != null, ct);
            int staff = await users.CountAsync(u => u.Role == Roles.Admin || u.Role == Roles.SuperAdmin, ct);
            int moddeurs = await users.CountAsync(u => u.Role == Roles.Moddeur, ct);
            int onlineNow = await users.CountAsync(
                u => u.LastSeenAt != null && u.LastSeenAt >= onlineThreshold, ct);

            int topics = await _db.Topics.CountAsync(
                t => !t.IsDeleted && t.Status == TopicStatus.Published, ct);
            int comments = await _db.Comments.CountAsync(c => !c.IsDeleted, ct);
            int reportsOpen = await _db.Reports.CountAsync(r => r.Status == ReportStatus.Open, ct);

            StorageStats storage = await _storage.GetAsync(ct);
            double storageMo = Math.Round(storage.TotalBytes / 1024d / 1024d, 1);

            return new AdminOverviewStats(
                TotalUsers: totalUsers,
                NewUsers7d: newUsers7d,
                Verified: verified,
                VerifiedPct: Percent(verified, totalUsers),
                Banned: banned,
                BannedPct: Percent(banned, totalUsers),
                Frozen: frozen,
                Staff: staff,
                Moddeurs: moddeurs,
                OnlineNow: onlineNow,
                Topics: topics,
                Comments: comments,
                ReportsOpen: reportsOpen,
                StorageMo: storageMo);
        }

        public async Task<IReadOnlyList<DailyCount>> GetSignupsAsync(int days = 30, CancellationToken ct = default)
        {
            (DateTime from, DateOnly firstDay, int span) = Window(days);

            List<DateTime> created = await _db.Users
                .Where(u => u.CreatedAt >= from)
                .Select(u => u.CreatedAt)
                .ToListAsync(ct);

            Dictionary<DateOnly, int> byDay = created
                .GroupBy(ToDay)
                .ToDictionary(g => g.Key, g => g.Count());

            return FillDays(firstDay, span, d => new DailyCount(d, byDay.GetValueOrDefault(d)));
        }

        public async Task<IReadOnlyList<ContentPoint>> GetContentTrendAsync(int days = 14, CancellationToken ct = default)
        {
            (DateTime from, DateOnly firstDay, int span) = Window(days);

            List<DateTime> topicDays = await _db.Topics
                .Where(t => !t.IsDeleted && t.CreatedAt >= from)
                .Select(t => t.CreatedAt)
                .ToListAsync(ct);

            List<DateTime> commentDays = await _db.Comments
                .Where(c => !c.IsDeleted && c.CreatedAt >= from)
                .Select(c => c.CreatedAt)
                .ToListAsync(ct);

            Dictionary<DateOnly, int> topics = topicDays.GroupBy(ToDay).ToDictionary(g => g.Key, g => g.Count());
            Dictionary<DateOnly, int> comments = commentDays.GroupBy(ToDay).ToDictionary(g => g.Key, g => g.Count());

            return FillDays(firstDay, span,
                d => new ContentPoint(d, topics.GetValueOrDefault(d), comments.GetValueOrDefault(d)));
        }

        public async Task<IReadOnlyList<ReportsPoint>> GetReportsTrendAsync(int days = 14, CancellationToken ct = default)
        {
            (DateTime from, DateOnly firstDay, int span) = Window(days);

            // « Ouvert » = signalement créé ce jour-là ; « résolu » = passé à Resolved ce jour-là
            // (via ResolvedAt). Deux séries indépendantes alignées sur le même intervalle.
            List<DateTime> opened = await _db.Reports
                .Where(r => r.CreatedAt >= from)
                .Select(r => r.CreatedAt)
                .ToListAsync(ct);

            List<DateTime> resolved = await _db.Reports
                .Where(r => r.Status == ReportStatus.Resolved && r.ResolvedAt != null && r.ResolvedAt >= from)
                .Select(r => r.ResolvedAt!.Value)
                .ToListAsync(ct);

            Dictionary<DateOnly, int> openByDay = opened.GroupBy(ToDay).ToDictionary(g => g.Key, g => g.Count());
            Dictionary<DateOnly, int> resolvedByDay = resolved.GroupBy(ToDay).ToDictionary(g => g.Key, g => g.Count());

            return FillDays(firstDay, span,
                d => new ReportsPoint(d, openByDay.GetValueOrDefault(d), resolvedByDay.GetValueOrDefault(d)));
        }

        public async Task<AdminDistributions> GetDistributionsAsync(CancellationToken ct = default)
        {
            // GROUP BY sur colonnes scalaires -> traduisible Npgsql, on garde tout côté SQL.
            List<(string Role, int Count)> roleGroups = (await _db.Users
                .GroupBy(u => u.Role)
                .Select(g => new { Role = g.Key, Count = g.Count() })
                .ToListAsync(ct))
                .Select(x => (x.Role, x.Count))
                .ToList();

            int moddeurs = roleGroups.Where(g => g.Role == Roles.Moddeur).Sum(g => g.Count);
            int admins = roleGroups.Where(g => g.Role == Roles.Admin || g.Role == Roles.SuperAdmin).Sum(g => g.Count);
            int regular = roleGroups.Sum(g => g.Count) - moddeurs - admins; // tout le reste (USER, BANNED, MODERATEUR...)

            var roles = new List<DistributionSlice>
            {
                new("user", regular),
                new("moddeur", moddeurs),
                new("admin", admins),
            };

            // Statuts exclusifs (cf. doc de classe) — 3 COUNT traduisibles.
            int banned = await _db.Users.CountAsync(u => u.Role == Roles.Banned, ct);
            int frozen = await _db.Users.CountAsync(u => u.Role != Roles.Banned && u.FrozenAt != null, ct);
            int active = await _db.Users.CountAsync(u => u.Role != Roles.Banned && u.FrozenAt == null, ct);

            var statuses = new List<DistributionSlice>
            {
                new("active", active),
                new("frozen", frozen),
                new("banned", banned),
            };

            List<DistributionSlice> languages = (await _db.Users
                .GroupBy(u => u.PreferredLanguage)
                .Select(g => new { Lang = g.Key, Count = g.Count() })
                .ToListAsync(ct))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Lang, StringComparer.Ordinal)
                .Select(x => new DistributionSlice(x.Lang, x.Count))
                .ToList();

            return new AdminDistributions(roles, statuses, languages);
        }

        public async Task<IReadOnlyList<MethodCount>> GetTrafficByMethodAsync(int days = 30, CancellationToken ct = default)
        {
            TrafficAggregate agg = await GetTrafficAsync(days, top: 7, ct);
            return agg.Methods.Select(m => new MethodCount(m.Method, m.Count)).ToList();
        }

        public async Task<IReadOnlyList<EndpointHit>> GetTopEndpointsAsync(int days = 30, int top = 7, CancellationToken ct = default)
        {
            TrafficAggregate agg = await GetTrafficAsync(days, top, ct);
            return agg.TopEndpoints.Select(e => new EndpointHit(e.Method, e.Path, e.Hits)).ToList();
        }

        // --------------------------------------------------------------------

        /// <summary>
        /// Agrégation trafic mémoïsée (TTL 60 s, clé distincte par days/top), cohérente avec
        /// le cache de StorageStatsService. Le scan des JSONL est I/O-lourd : on évite de le
        /// rejouer pour des appels rapprochés (méthodes + endpoints partagent l'entrée).
        /// </summary>
        private Task<TrafficAggregate> GetTrafficAsync(int days, int top, CancellationToken ct)
        {
            string key = $"admin:stats:traffic:{days}:{top}";
            if (_cache.TryGetValue(key, out TrafficAggregate? cached) && cached is not null)
                return Task.FromResult(cached);

            return ComputeTrafficAsync(key, days, top, ct);
        }

        private async Task<TrafficAggregate> ComputeTrafficAsync(string key, int days, int top, CancellationToken ct)
        {
            TrafficAggregate agg = await _auditReader.AggregateTrafficAsync(days, top, ct);
            _cache.Set(key, agg, TrafficCacheTtl);
            return agg;
        }

        private static double Percent(int part, int total) =>
            total == 0 ? 0 : Math.Round(part * 100d / total, 1);

        /// <summary>Jour UTC d'un instant (tronqué à la date, en UTC).</summary>
        private static DateOnly ToDay(DateTime ts) =>
            DateOnly.FromDateTime(ts.ToUniversalTime());

        /// <summary>
        /// Fenêtre [today-days+1 .. today] UTC. Borne basse = minuit UTC du premier jour inclus
        /// (filtre SQL), premier <see cref="DateOnly"/> et nombre de jours pour le remplissage.
        /// </summary>
        private static (DateTime From, DateOnly FirstDay, int Span) Window(int days)
        {
            days = Math.Clamp(days, 1, 90);
            DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
            DateOnly firstDay = today.AddDays(-(days - 1));
            DateTime from = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            return (from, firstDay, days);
        }

        private static IReadOnlyList<T> FillDays<T>(DateOnly firstDay, int span, Func<DateOnly, T> factory)
        {
            var result = new List<T>(span);
            for (int i = 0; i < span; i++)
                result.Add(factory(firstDay.AddDays(i)));
            return result;
        }
    }
}
