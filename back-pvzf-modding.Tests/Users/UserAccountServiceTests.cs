using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Worker;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using BoilerplateJWT.Tests.TestDoubles;
using Xunit;

namespace BoilerplateJWT.Tests.Users
{
    /// <summary>
    /// Tests de <see cref="UserAccountService"/> sur EF InMemory : update profil (mot de passe
    /// invalide, introuvable, invalidation refresh sur changement MDP), delete, slug (validation,
    /// cooldown, conflit, bypass admin), visibilité, langue (whitelist), profil/utilisateur public
    /// (réputation, privé masqué), pdp, et flux de vérification email (file + audit, token expiré).
    /// </summary>
    public sealed class UserAccountServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly RecordingAuditLogger _audit = new();
        private readonly FakeSlugService _slug = new();
        private readonly BackgroundTaskQueue _queue = new();
        private readonly ServiceProvider _provider;
        private readonly FakeMailSender _mail = new();
        private readonly UserAccountService _service;
        private readonly string _dbName;

        public UserAccountServiceTests()
        {
            _dbName = $"useraccount-tests-{Guid.NewGuid()}";
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(_dbName)
                .Options;
            _db = new AppDbContext(options);

            ServiceCollection services = new();
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
            services.AddSingleton<IMailSender>(_mail);
            _provider = services.BuildServiceProvider();

            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["App:BaseUrl"] = "https://app.test",
                    ["App:Name"] = "PVZF"
                })
                .Build();

            _service = new UserAccountService(
                _db, config, _queue,
                _provider.GetRequiredService<IServiceScopeFactory>(),
                _audit, _slug, SessionRevokers.Real(_db, _audit));
        }

        public void Dispose()
        {
            _db.Dispose();
            _provider.Dispose();
            GC.SuppressFinalize(this);
        }

        private const string CurrentPassword = "Curr3nt!Passw0rd";
        private static readonly string CurrentPasswordHash = BCrypt.Net.BCrypt.HashPassword(CurrentPassword, workFactor: 4);

        private User Seed(string slug, string role = Roles.User, bool verified = false, bool isPublic = false, DateTime? slugChangedAt = null)
        {
            User u = new()
            {
                Email = $"{slug}@t.local", Slug = slug, Username = slug, Password = CurrentPasswordHash, Role = role,
                IsVerified = verified, IsPublic = isPublic, SlugChangedAt = slugChangedAt
            };
            _db.Users.Add(u);
            _db.SaveChanges();
            return u;
        }

        /// <summary>Id d'un compte seedé ; 0 (aucun compte) pour un slug inconnu.</summary>
        private int IdOf(string slug) => _db.Users.Where(u => u.Slug == slug).Select(u => u.Id).FirstOrDefault();

        private void SeedSession(int userId)
        {
            _db.RefreshTokens.Add(new RefreshToken
            {
                Token = TokenHasher.Hash(Guid.NewGuid().ToString("N")),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                SessionExpiresAt = DateTime.UtcNow.AddDays(30),
                UserId = userId,
            });
            _db.SaveChanges();
        }

        private void SeedMcpToken(int userId)
        {
            _db.McpAccessTokens.Add(McpTokenFixtures.Active(userId));
            _db.SaveChanges();
        }

        // ---- Identité par id (jamais par slug) ----

        [Fact]
        public async Task AccountLookup_ById_SurvivesSlugChange_AndNeverResolvesTheNewOwnerOfTheOldSlug()
        {
            User alice = Seed("alice-old");
            Assert.Equal(UpdateSlugStatus.Ok, (await _service.UpdateSlugAsync(alice.Id, new UpdateSlugRequest("alice-new"))).Status);
            User mallory = Seed("alice-old");

            Assert.Equal(alice.Id, (await _service.GetByIdAsync(alice.Id))!.Id);
            Assert.Equal(UpdateProfileStatus.Ok, (await _service.UpdateProfileAsync(alice.Id, new UpdateUserRequest("alice", null, null))).Status);
            Assert.Equal("alice", (await _db.Users.AsNoTracking().SingleAsync(u => u.Id == alice.Id)).Username);
            Assert.Equal("alice-old", (await _db.Users.AsNoTracking().SingleAsync(u => u.Id == mallory.Id)).Username);
        }

        // ---- UpdateProfile ----

        [Fact]
        public async Task UpdateProfile_NotFound()
        {
            UpdateProfileResult r = await _service.UpdateProfileAsync(IdOf("ghost"), new UpdateUserRequest(null, null, null));
            Assert.Equal(UpdateProfileStatus.NotFound, r.Status);
        }

        [Fact]
        public async Task UpdateProfile_InvalidPassword_RejectedBeforeLookup()
        {
            UpdateProfileResult r = await _service.UpdateProfileAsync(IdOf("any"), new UpdateUserRequest(null, "weak", null));
            Assert.Equal(UpdateProfileStatus.InvalidPassword, r.Status);
            Assert.NotNull(r.PolicyError);
        }

        [Fact]
        public async Task UpdateProfile_UsernameOnly_NoPasswordChange_NoRevocation()
        {
            User alice = Seed("alice");
            SeedSession(alice.Id);
            UpdateProfileResult r = await _service.UpdateProfileAsync(alice.Id, new UpdateUserRequest("newname", null, null));

            Assert.Equal(UpdateProfileStatus.Ok, r.Status);
            Assert.False(r.PasswordChanged);
            Assert.Equal("newname", (await _db.Users.SingleAsync(u => u.Slug == "alice")).Username);
            Assert.Equal(1, await _db.RefreshTokens.CountAsync(rt => rt.UserId == alice.Id));
            Assert.DoesNotContain(_audit.Entries, e => e.action == AccountSessionRevoker.AuditAction);
            Assert.Contains(_audit.Entries, e => e.action == "USER_PROFILE_UPDATED");
        }

        [Fact]
        public async Task UpdateProfile_PasswordChange_RevokesSessionsAndMcpTokens()
        {
            User bob = Seed("bob");
            SeedSession(bob.Id);
            SeedMcpToken(bob.Id);

            UpdateProfileResult r = await _service.UpdateProfileAsync(bob.Id,
                new UpdateUserRequest(null, "Str0ng!Passw0rd", null, CurrentPassword));

            Assert.Equal(UpdateProfileStatus.Ok, r.Status);
            Assert.True(r.PasswordChanged);
            Assert.Equal(0, await _db.RefreshTokens.CountAsync(rt => rt.UserId == bob.Id));
            Assert.NotNull((await _db.McpAccessTokens.SingleAsync(t => t.OwnerId == bob.Id)).RevokedAt);
            Assert.Contains(_audit.Entries, e => e.action == AccountSessionRevoker.AuditAction);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("wrong-password")]
        public async Task UpdateProfile_PasswordChange_WithoutValidCurrentPassword_IsRefused(string? current)
        {
            User carol = Seed("carol");
            string hashBefore = carol.Password;
            SeedSession(carol.Id);

            UpdateProfileResult r = await _service.UpdateProfileAsync(IdOf("carol"),
                new UpdateUserRequest(null, "Str0ng!Passw0rd", null, current));

            Assert.Equal(UpdateProfileStatus.WrongCurrentPassword, r.Status);
            Assert.Equal(hashBefore, (await _db.Users.AsNoTracking().SingleAsync(u => u.Id == carol.Id)).Password);
            Assert.Equal(1, await _db.RefreshTokens.CountAsync(rt => rt.UserId == carol.Id));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("wrong-password")]
        public async Task UpdateProfile_EmailChange_WithoutValidCurrentPassword_IsRefused(string? current)
        {
            Seed("dave");

            UpdateProfileResult r = await _service.UpdateProfileAsync(IdOf("dave"),
                new UpdateUserRequest(null, null, "attacker@evil.test", current));

            Assert.Equal(UpdateProfileStatus.WrongCurrentPassword, r.Status);
            Assert.Equal("dave@t.local", (await _db.Users.AsNoTracking().SingleAsync(u => u.Slug == "dave")).Email);
        }

        [Fact]
        public async Task UpdateProfile_EmailChange_WithCurrentPassword_Succeeds()
        {
            Seed("erin");

            UpdateProfileResult r = await _service.UpdateProfileAsync(IdOf("erin"),
                new UpdateUserRequest(null, null, "Erin.New@T.local", CurrentPassword));

            Assert.Equal(UpdateProfileStatus.Ok, r.Status);
            User erin = await _db.Users.AsNoTracking().SingleAsync(u => u.Slug == "erin");
            Assert.Equal("erin.new@t.local", erin.Email);
            Assert.False(erin.IsVerified);
        }

        [Fact]
        public async Task UpdateProfile_SameEmail_DoesNotRequireCurrentPassword()
        {
            Seed("fred");

            UpdateProfileResult r = await _service.UpdateProfileAsync(IdOf("fred"),
                new UpdateUserRequest("Fred", null, "FRED@t.local"));

            Assert.Equal(UpdateProfileStatus.Ok, r.Status);
        }

        // ---- Delete ----

        [Fact]
        public async Task Delete_RemovesUser_AndAudits()
        {
            Seed("todelete");
            Assert.True(await _service.DeleteAsync(IdOf("todelete")));
            Assert.False(await _db.Users.AnyAsync(u => u.Slug == "todelete"));
            Assert.Contains(_audit.Entries, e => e.action == "USER_ACCOUNT_DELETED");
        }

        [Fact]
        public async Task Delete_NotFound_ReturnsFalse()
        {
            Assert.False(await _service.DeleteAsync(IdOf("ghost")));
        }

        // ---- UpdateSlug ----

        [Fact]
        public async Task UpdateSlug_NotFound()
        {
            Assert.Equal(UpdateSlugStatus.NotFound, (await _service.UpdateSlugAsync(IdOf("ghost"), new UpdateSlugRequest("new-slug"))).Status);
        }

        [Fact]
        public async Task UpdateSlug_Invalid_BadRequest()
        {
            Seed("user1");
            _slug.ValidProvided = false;
            Assert.Equal(UpdateSlugStatus.BadRequest, (await _service.UpdateSlugAsync(IdOf("user1"), new UpdateSlugRequest("bad"))).Status);
        }

        [Fact]
        public async Task UpdateSlug_SameAsCurrent_BadRequest()
        {
            Seed("same");
            Assert.Equal(UpdateSlugStatus.BadRequest, (await _service.UpdateSlugAsync(IdOf("same"), new UpdateSlugRequest("same"))).Status);
        }

        [Fact]
        public async Task UpdateSlug_Cooldown_ForNonAdmin()
        {
            Seed("cooldown", slugChangedAt: DateTime.UtcNow.AddHours(-1)); // < 24h
            UpdateSlugResult r = await _service.UpdateSlugAsync(IdOf("cooldown"), new UpdateSlugRequest("new-one"));
            Assert.Equal(UpdateSlugStatus.Cooldown, r.Status);
            Assert.NotNull(r.NextAllowedAt);
        }

        [Fact]
        public async Task UpdateSlug_AdminBypassesCooldown()
        {
            Seed("adminslug", role: Roles.Admin, slugChangedAt: DateTime.UtcNow.AddHours(-1));
            UpdateSlugResult r = await _service.UpdateSlugAsync(IdOf("adminslug"), new UpdateSlugRequest("new-admin-slug"));
            Assert.Equal(UpdateSlugStatus.Ok, r.Status);
        }

        [Fact]
        public async Task UpdateSlug_Taken_Conflict()
        {
            Seed("taker");
            _slug.SlugTaken = true;
            Assert.Equal(UpdateSlugStatus.Conflict, (await _service.UpdateSlugAsync(IdOf("taker"), new UpdateSlugRequest("collision"))).Status);
        }

        [Fact]
        public async Task UpdateSlug_Ok_PersistsAndStampsChangedAt()
        {
            Seed("changer");
            UpdateSlugResult r = await _service.UpdateSlugAsync(IdOf("changer"), new UpdateSlugRequest("BrandNew"));
            Assert.Equal(UpdateSlugStatus.Ok, r.Status);

            User u = await _db.Users.SingleAsync(x => x.Id == 1 || x.Slug == "brandnew");
            Assert.Equal("brandnew", u.Slug); // lowercased
            Assert.NotNull(u.SlugChangedAt);
        }

        // ---- Visibility / Language ----

        [Fact]
        public async Task UpdateVisibility_TogglesAndAudits()
        {
            Seed("vis");
            UpdateVisibilityResult r = await _service.UpdateVisibilityAsync(IdOf("vis"), true);
            Assert.True(r.Found);
            Assert.True(r.IsPublic);
            Assert.Contains(_audit.Entries, e => e.action == "USER_VISIBILITY_UPDATED");
        }

        [Fact]
        public async Task UpdateVisibility_NotFound()
        {
            Assert.False((await _service.UpdateVisibilityAsync(IdOf("ghost"), true)).Found);
        }

        [Fact]
        public async Task UpdateLanguage_Unsupported()
        {
            UpdateLanguageResult r = await _service.UpdateLanguageAsync(IdOf("any"), "xx-bogus");
            Assert.True(r.Unsupported);
        }

        [Fact]
        public async Task UpdateLanguage_NotFound_WhenSupportedButUserMissing()
        {
            UpdateLanguageResult r = await _service.UpdateLanguageAsync(IdOf("ghost"), "fr");
            Assert.False(r.Found);
            Assert.False(r.Unsupported);
        }

        [Fact]
        public async Task UpdateLanguage_Ok_CanonicalizesCase()
        {
            Seed("languser");
            UpdateLanguageResult r = await _service.UpdateLanguageAsync(IdOf("languser"), "FR");
            Assert.True(r.Found);
            Assert.Equal("fr", r.Language);
        }

        // ---- Public profile ----

        [Fact]
        public async Task GetPublicProfile_PrivateUser_ReturnsPrivate_NoPayload()
        {
            Seed("private", isPublic: false);
            PublicProfileResult result = await _service.GetPublicProfileAsync("private");
            Assert.Equal(PublicProfileStatus.Private, result.Status);
            // Aucune donnée sensible ne fuit sur un profil privé.
            Assert.Null(result.Profile);
        }

        [Fact]
        public async Task GetPublicProfile_UnknownSlug_ReturnsNotFound()
        {
            PublicProfileResult result = await _service.GetPublicProfileAsync("ghost");
            Assert.Equal(PublicProfileStatus.NotFound, result.Status);
            Assert.Null(result.Profile);
        }

        [Fact]
        public async Task GetPublicProfile_EmptySlug_ReturnsNotFound()
        {
            PublicProfileResult result = await _service.GetPublicProfileAsync("   ");
            Assert.Equal(PublicProfileStatus.NotFound, result.Status);
        }

        [Fact]
        public async Task GetPublicProfile_Public_SanitizesRoleAndSumsReputation()
        {
            User u = Seed("pub", role: Roles.Admin, isPublic: true);
            // 2 réactions sur topic, 1 sur commentaire de l'utilisateur.
            Domain.Entities.Forum.Topic topic = new()
            {
                Slug = "t", Title = "T", Type = Domain.Entities.Forum.TopicType.Question,
                Status = Domain.Entities.Forum.TopicStatus.Published, Language = "en",
                BodyMarkdown = "b", AuthorId = u.Id, CreatedAt = DateTime.UtcNow, LastActivityAt = DateTime.UtcNow
            };
            _db.Topics.Add(topic);
            _db.SaveChanges();
            Domain.Entities.Forum.Comment comment = new() { TopicId = topic.Id, AuthorId = u.Id, BodyMarkdown = "c", CreatedAt = DateTime.UtcNow };
            _db.Comments.Add(comment);
            _db.SaveChanges();
            _db.Reactions.AddRange(
                new Domain.Entities.Forum.Reaction { TopicId = topic.Id, UserId = 999, Type = Domain.Entities.Forum.ReactionType.Heart },
                new Domain.Entities.Forum.Reaction { TopicId = topic.Id, UserId = 998, Type = Domain.Entities.Forum.ReactionType.ThumbsUp },
                new Domain.Entities.Forum.Reaction { CommentId = comment.Id, UserId = 997, Type = Domain.Entities.Forum.ReactionType.Rocket });
            _db.SaveChanges();

            PublicProfileResult result = await _service.GetPublicProfileAsync("pub");

            Assert.Equal(PublicProfileStatus.Found, result.Status);
            PublicProfileResponse profile = Assert.IsType<PublicProfileResponse>(result.Profile);
            Assert.Equal(Roles.User, profile.Role); // ADMIN masqué en USER
            Assert.Equal(3, profile.Reputation);
        }

        [Fact]
        public async Task GetPublicUser_PrivateReturnsNull_PublicReturnsUser()
        {
            Seed("privu", isPublic: false);
            Seed("pubu", isPublic: true);
            Assert.Null(await _service.GetPublicUserAsync("privu"));
            Assert.NotNull(await _service.GetPublicUserAsync("PUBU")); // normalisation casse
        }

        // ---- Pdp ----

        [Fact]
        public async Task UpdatePdpPath_PersistsAndAudits()
        {
            Seed("pdp");
            Assert.True(await _service.UpdatePdpPathAsync(IdOf("pdp"), "uploads/profile-pictures/x.webp"));
            Assert.Equal("uploads/profile-pictures/x.webp", (await _db.Users.SingleAsync(u => u.Slug == "pdp")).PdpPath);
            Assert.Contains(_audit.Entries, e => e.action == "USER_PDP_UPDATED");
        }

        [Fact]
        public async Task UpdatePdpPath_NotFound()
        {
            Assert.False(await _service.UpdatePdpPathAsync(IdOf("ghost"), "x"));
        }

        // ---- Verification email ----

        [Fact]
        public async Task SendVerification_NotFound()
        {
            Assert.Equal(SendVerificationStatus.NotFound, (await _service.SendVerificationEmailAsync(IdOf("ghost"))).Status);
        }

        [Fact]
        public async Task SendVerification_AlreadyVerified()
        {
            Seed("verified", verified: true);
            Assert.Equal(SendVerificationStatus.AlreadyVerified, (await _service.SendVerificationEmailAsync(IdOf("verified"))).Status);
        }

        [Fact]
        public async Task SendVerification_Queued_RunsWorkItem_SendsEmail_AndAudits()
        {
            Seed("unverified", verified: false);

            SendVerificationResult r = await _service.SendVerificationEmailAsync(IdOf("unverified"));
            Assert.Equal(SendVerificationStatus.Queued, r.Status);
            Assert.Contains(_audit.Entries, e => e.action == "VERIFY_EMAIL_SENT");

            // Exécute le work item mis en file (comme le worker) : un token est créé et l'email envoyé.
            Func<CancellationToken, Task> work = await _queue.DequeueAsync(CancellationToken.None);
            await work(CancellationToken.None);

            Assert.Single(_mail.Sent);
            Assert.True(await _db.VerificationTokens.AnyAsync());
        }

        // ---- Verify email ----

        [Fact]
        public async Task VerifyEmail_NullToken_Invalid()
        {
            Assert.Equal(VerifyEmailStatus.Invalid, (await _service.VerifyEmailAsync("   ")).Status);
        }

        [Fact]
        public async Task VerifyEmail_UnknownToken_Invalid()
        {
            Assert.Equal(VerifyEmailStatus.Invalid, (await _service.VerifyEmailAsync("nope")).Status);
        }

        [Fact]
        public async Task VerifyEmail_Expired()
        {
            User u = Seed("expiry");
            (string plain, VerificationToken token) = VerifyTokenFactory.CreateVerifyToken(u);
            // Force l'expiration via réflexion sur init-only.
            typeof(VerificationToken).GetProperty(nameof(VerificationToken.ExpirationDate))!
                .SetValue(token, DateTime.UtcNow.AddMinutes(-1));
            _db.VerificationTokens.Add(token);
            await _db.SaveChangesAsync();

            Assert.Equal(VerifyEmailStatus.Expired, (await _service.VerifyEmailAsync(plain)).Status);
        }

        [Fact]
        public async Task VerifyEmail_Valid_MarksVerified_RemovesToken_Audits()
        {
            User u = Seed("toverify");
            (string plain, VerificationToken token) = VerifyTokenFactory.CreateVerifyToken(u);
            _db.VerificationTokens.Add(token);
            await _db.SaveChangesAsync();

            VerifyEmailResult r = await _service.VerifyEmailAsync(plain);

            Assert.Equal(VerifyEmailStatus.Ok, r.Status);
            Assert.True((await _db.Users.SingleAsync(x => x.Slug == "toverify")).IsVerified);
            Assert.False(await _db.VerificationTokens.AnyAsync());
            Assert.Contains(_audit.Entries, e => e.action == "USER_EMAIL_VERIFIED");
        }

        // ---- fakes ----

        private sealed class FakeSlugService : ISlugService
        {
            public bool ValidProvided { get; set; } = true;
            public bool SlugTaken { get; set; }

            public bool IsValidUserProvidedSlug(string slug) => ValidProvided;
            public Task<bool> IsSlugTakenAsync(string slug, int? excludeUserId = null, CancellationToken ct = default) => Task.FromResult(SlugTaken);

            public string Normalize(string input, int? maxLength = null) => input;
            public Task<string> GenerateUniqueSlugAsync(string baseName, CancellationToken ct = default) => Task.FromResult(baseName);
            public Task<string> GenerateUniqueTopicSlugAsync(string title, CancellationToken ct = default) => Task.FromResult(title);
            public Task<string> GenerateUniqueModuleSlugAsync(string title, CancellationToken ct = default) => Task.FromResult(title);
            public Task<string> GenerateUniqueLessonSlugAsync(string title, CancellationToken ct = default) => Task.FromResult(title);
        }

        private sealed class RecordingAuditLogger : IAuditLogger
        {
            public List<(string action, int? userId, string message)> Entries { get; } = new();
            public Task LogAsync(string action, int? userId, string message) { Entries.Add((action, userId, message)); return Task.CompletedTask; }
            public Task LogAsync(AuditLogEntry entry) { Entries.Add((entry.Action, entry.UserId, entry.Message ?? "")); return Task.CompletedTask; }
        }

        private sealed class FakeMailSender : IMailSender
        {
            public List<(string to, string subject)> Sent { get; } = new();
            public Task<bool> SendEmailAsync(OutgoingEmail email, CancellationToken ct = default)
            {
                Sent.Add((email.To, email.Subject));
                return Task.FromResult(true);
            }
        }
    }
}
