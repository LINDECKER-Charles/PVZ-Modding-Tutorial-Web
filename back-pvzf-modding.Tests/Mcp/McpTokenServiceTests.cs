using System.Net;
using BoilerplateJWT.API_Layer.Dtos.Mcp;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Mcp;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using BoilerplateJWT.Tests.Controllers.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace BoilerplateJWT.Tests.Mcp
{
    /// <summary>Cycle de vie des jetons : émission, stockage haché, expiration, révocation, plafonnement par rôle, IP.</summary>
    public sealed class McpTokenServiceTests : IDisposable
    {
        private const int AdminId = 1;
        private const int SuperAdminId = 2;
        private const int OtherAdminId = 3;
        private const int ModeratorId = 4;

        private readonly AppDbContext _db;
        private readonly RecordingAuditLogger _audit = new();
        private readonly ManualClock _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        private readonly McpOptions _options = new() { Enabled = true, MaxTokenLifetimeDays = 90, MaxActiveTokensPerOwner = 3 };
        private readonly McpTokenService _service;

        public McpTokenServiceTests()
        {
            _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"mcp-tokens-{Guid.NewGuid():N}").Options);
            _db.Users.AddRange(
                NewUser(AdminId, Roles.Admin),
                NewUser(SuperAdminId, Roles.SuperAdmin),
                NewUser(OtherAdminId, Roles.Admin),
                NewUser(ModeratorId, Roles.Moderateur));
            _db.SaveChanges();

            _service = new McpTokenService(_db, _audit, new EmptyAuditLogReader(), new StaticOptions(_options), _clock);
        }

        public void Dispose() => _db.Dispose();

        [Fact]
        public async Task Create_returns_secret_once_and_stores_only_its_hash()
        {
            McpTokenCreated created = await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead, McpScopes.TutorialWrite]);

            Assert.StartsWith(McpTokenService.SecretPrefix, created.Secret);
            Assert.Equal(McpTokenService.SecretLength, created.Secret.Length);
            Assert.StartsWith(created.Token.DisplayPrefix, created.Secret);

            McpAccessToken row = await _db.McpAccessTokens.SingleAsync();
            Assert.Equal(TokenHasher.Hash(created.Secret), row.TokenHash);
            Assert.DoesNotContain(created.Secret, row.TokenHash + row.DisplayPrefix + row.Name);
            Assert.Equal(_clock.GetUtcNow().UtcDateTime.AddDays(7), row.ExpiresAt);
            Assert.Equal(McpTokenStatus.Active, created.Token.Status);

            (string action, _, string message) = Assert.Single(_audit.Entries);
            Assert.Equal(McpAudit.TokenCreated, action);
            Assert.DoesNotContain(created.Secret, message);
        }

        [Fact]
        public async Task Two_tokens_never_share_a_secret()
        {
            McpTokenCreated a = await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead]);
            McpTokenCreated b = await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead]);
            Assert.NotEqual(a.Secret, b.Secret);
        }

        [Theory]
        [InlineData(Roles.Moderateur)]
        [InlineData(Roles.Moddeur)]
        [InlineData(Roles.User)]
        public async Task Only_administrators_can_create_tokens(string role)
        {
            var result = await _service.CreateAsync(ModeratorId, role, Request([McpScopes.ForumRead]));
            Assert.False(result.Success);
            Assert.Empty(_db.McpAccessTokens);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(91)]
        public async Task Expiration_is_mandatory_and_capped(int days)
        {
            var result = await _service.CreateAsync(AdminId, Roles.Admin, Request([McpScopes.TutorialRead]) with { ExpiresInDays = days });
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Scopes_are_validated_against_catalog_role_and_read_only()
        {
            Assert.False((await _service.CreateAsync(AdminId, Roles.Admin, Request([]))).Success);
            Assert.False((await _service.CreateAsync(AdminId, Roles.Admin, Request(["db:drop"]))).Success);
            Assert.False((await _service.CreateAsync(AdminId, Roles.Admin, Request([McpScopes.TutorialWrite]) with { ReadOnly = true })).Success);
            Assert.True((await _service.CreateAsync(AdminId, Roles.Admin, Request([McpScopes.TutorialRead]) with { ReadOnly = true })).Success);
        }

        [Fact]
        public async Task Active_tokens_per_owner_are_limited()
        {
            for (int i = 0; i < _options.MaxActiveTokensPerOwner; i++)
                await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead]);

            Assert.False((await _service.CreateAsync(AdminId, Roles.Admin, Request([McpScopes.TutorialRead]))).Success);
            Assert.True((await _service.CreateAsync(OtherAdminId, Roles.Admin, Request([McpScopes.TutorialRead]))).Success);
        }

        [Fact]
        public async Task Authenticate_accepts_the_secret_and_records_usage()
        {
            McpTokenCreated created = await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead, McpScopes.AuditRead]);

            McpAuthenticationResult auth = await _service.AuthenticateAsync(created.Secret, IPAddress.Parse("203.0.113.9"));

            Assert.Equal(McpAuthFailure.None, auth.Failure);
            Assert.NotNull(auth.Caller);
            Assert.Equal(AdminId, auth.Caller!.OwnerId);
            Assert.Equal(Roles.Admin, auth.Caller.OwnerRole);
            Assert.True(auth.Caller.Has(McpScopes.AuditRead));
            Assert.False(auth.Caller.Has(McpScopes.TutorialWrite));

            McpAccessToken row = await _db.McpAccessTokens.AsNoTracking().SingleAsync();
            Assert.Equal(1, row.UseCount);
            Assert.Equal("203.0.113.9", row.LastUsedIp);
            Assert.Equal(_clock.GetUtcNow().UtcDateTime, row.LastUsedAt);
        }

        [Theory]
        [InlineData("", McpAuthFailure.Missing)]
        [InlineData("not-a-token", McpAuthFailure.Malformed)]
        [InlineData("pvzfmcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", McpAuthFailure.Unknown)]
        public async Task Authenticate_rejects_missing_malformed_or_unknown(string secret, McpAuthFailure expected)
        {
            await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead]);
            Assert.Equal(expected, (await _service.AuthenticateAsync(secret, null)).Failure);
        }

        [Fact]
        public async Task Expired_token_is_refused()
        {
            McpTokenCreated created = await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead]);
            _clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));

            Assert.Equal(McpAuthFailure.Expired, (await _service.AuthenticateAsync(created.Secret, null)).Failure);
            Assert.Equal(McpTokenStatus.Expired, (await _service.ListAsync(AdminId, Roles.Admin, false)).Single().Status);
        }

        [Fact]
        public async Task Revocation_is_owner_or_super_admin_only_and_immediate()
        {
            McpTokenCreated created = await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead]);

            Assert.False((await _service.RevokeAsync(OtherAdminId, Roles.Admin, created.Token.Id)).Success);
            Assert.Equal(McpAuthFailure.None, (await _service.AuthenticateAsync(created.Secret, null)).Failure);

            Assert.True((await _service.RevokeAsync(SuperAdminId, Roles.SuperAdmin, created.Token.Id)).Success);
            Assert.Equal(McpAuthFailure.Revoked, (await _service.AuthenticateAsync(created.Secret, null)).Failure);

            McpAccessToken row = await _db.McpAccessTokens.AsNoTracking().SingleAsync();
            Assert.Equal(SuperAdminId, row.RevokedById);
            Assert.Contains(_audit.Entries, e => e.action == McpAudit.TokenRevoked);
        }

        [Fact]
        public async Task Demoted_or_banned_owner_makes_token_inoperative_and_suspended()
        {
            McpTokenCreated created = await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead]);
            User owner = await _db.Users.SingleAsync(u => u.Id == AdminId);

            owner.Role = Roles.Moderateur;
            await _db.SaveChangesAsync();
            Assert.Equal(McpAuthFailure.OwnerNotAllowed, (await _service.AuthenticateAsync(created.Secret, null)).Failure);
            Assert.Equal(McpTokenStatus.Suspended, (await _service.ListAsync(SuperAdminId, Roles.SuperAdmin, true)).Single().Status);

            owner.Role = Roles.Banned;
            await _db.SaveChangesAsync();
            Assert.Equal(McpAuthFailure.OwnerNotAllowed, (await _service.AuthenticateAsync(created.Secret, null)).Failure);

            owner.Role = Roles.Admin;
            await _db.SaveChangesAsync();
            Assert.Equal(McpAuthFailure.None, (await _service.AuthenticateAsync(created.Secret, null)).Failure);
        }

        [Fact]
        public async Task Effective_scopes_follow_the_owner_current_role()
        {
            McpTokenCreated created = await CreateAsync(SuperAdminId, Roles.SuperAdmin, [McpScopes.AuditRead, McpScopes.UsersModerate]);
            (await _db.Users.SingleAsync(u => u.Id == SuperAdminId)).Role = Roles.Admin;
            await _db.SaveChangesAsync();

            McpCaller caller = (await _service.AuthenticateAsync(created.Secret, null)).Caller!;
            Assert.Equal(Roles.Admin, caller.OwnerRole);
            Assert.True(caller.Has(McpScopes.AuditRead));
        }

        [Fact]
        public async Task Ip_restriction_is_enforced()
        {
            McpTokenCreated created = await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead], ["198.51.100.0/24"]);

            Assert.Equal(McpAuthFailure.None, (await _service.AuthenticateAsync(created.Secret, IPAddress.Parse("198.51.100.42"))).Failure);
            Assert.Equal(McpAuthFailure.IpNotAllowed, (await _service.AuthenticateAsync(created.Secret, IPAddress.Parse("203.0.113.1"))).Failure);
            Assert.Equal(McpAuthFailure.IpNotAllowed, (await _service.AuthenticateAsync(created.Secret, null)).Failure);
            Assert.False((await _service.CreateAsync(AdminId, Roles.Admin, Request([McpScopes.TutorialRead]) with { AllowedIps = ["not-an-ip"] })).Success);
        }

        [Fact]
        public async Task List_shows_own_tokens_and_all_only_for_super_admin()
        {
            await CreateAsync(AdminId, Roles.Admin, [McpScopes.TutorialRead]);
            await CreateAsync(OtherAdminId, Roles.Admin, [McpScopes.TutorialRead]);

            Assert.Single(await _service.ListAsync(AdminId, Roles.Admin, allOwners: true));
            Assert.Equal(2, (await _service.ListAsync(SuperAdminId, Roles.SuperAdmin, allOwners: true)).Count);
        }

        private async Task<McpTokenCreated> CreateAsync(int actorId, string role, IReadOnlyList<string> scopes, IReadOnlyList<string>? ips = null)
        {
            var result = await _service.CreateAsync(actorId, role, Request(scopes) with { AllowedIps = ips });
            Assert.True(result.Success, result.Message);
            return result.Data!;
        }

        private static CreateMcpTokenRequest Request(IReadOnlyList<string> scopes) => new("agent", scopes, 7);

        private static User NewUser(int id, string role) => new()
        {
            Id = id, Email = $"u{id}@test.local", Slug = $"u{id}", Username = $"u{id}", Password = "x", Role = role,
        };

        private sealed class ManualClock(DateTimeOffset now) : TimeProvider
        {
            private DateTimeOffset _now = now;
            public override DateTimeOffset GetUtcNow() => _now;
            public void Advance(TimeSpan by) => _now += by;
        }

        private sealed class StaticOptions(McpOptions value) : IOptionsMonitor<McpOptions>
        {
            public McpOptions CurrentValue => value;
            public McpOptions Get(string? name) => value;
            public IDisposable? OnChange(Action<McpOptions, string?> listener) => null;
        }

        private sealed class EmptyAuditLogReader : IAuditLogReader
        {
            public Task<AuditLogPage> QueryAsync(AuditLogQuery query, CancellationToken ct = default) => Task.FromResult(new AuditLogPage());
            public Task<TrafficAggregate> AggregateTrafficAsync(int days, int topEndpoints, CancellationToken ct = default) =>
                Task.FromResult(new TrafficAggregate());
        }
    }
}
