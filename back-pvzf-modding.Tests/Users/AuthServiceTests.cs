using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Users
{
    public class AuthServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly AuthService _service;
        private readonly RecordingAsyncAuditLogger _audit = new();
        private readonly FakeLanguageResolver _lang = new();

        public AuthServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"auth-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);

            JwtService jwt = new("test-signing-key-of-sufficient-length-256bits!!", "iss", "aud");
            RefreshService refresh = new(_db);
            SlugService slug = new(_db);

            _service = new AuthService(_db, jwt, refresh, _audit, slug, _lang);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private async Task<User> SeedUser(string email, string plainPassword, string role = Roles.User)
        {
            User u = new()
            {
                Email = email,
                Slug = email.Split('@')[0],
                Username = email.Split('@')[0],
                Password = BCrypt.Net.BCrypt.HashPassword(plainPassword),
                Role = role
            };
            _db.Users.Add(u);
            await _db.SaveChangesAsync();
            return u;
        }

        // --- LoginAsync ---

        [Fact]
        public async Task LoginAsync_ValidCredentials_IssuesTokens()
        {
            await SeedUser("alice@x.com", "Secret123!aa");

            AuthResult res = await _service.LoginAsync(new LoginRequest("Alice@X.com", "Secret123!aa"));

            Assert.True(res.Succeeded);
            Assert.NotNull(res.Tokens);
            Assert.Equal(Roles.User, res.Tokens!.Role);
            Assert.False(string.IsNullOrEmpty(res.Tokens.AccessToken));
            Assert.False(string.IsNullOrEmpty(res.Tokens.RefreshToken));
            Assert.Contains(_audit.Entries, e => e.action == "LOGIN");
        }

        [Fact]
        public async Task LoginAsync_WrongPassword_Fails()
        {
            await SeedUser("bob@x.com", "Secret123!aa");
            AuthResult res = await _service.LoginAsync(new LoginRequest("bob@x.com", "wrong-password"));
            Assert.False(res.Succeeded);
            Assert.Null(res.Tokens);
        }

        [Fact]
        public async Task LoginAsync_UnknownEmail_Fails() =>
            Assert.False((await _service.LoginAsync(new LoginRequest("nobody@x.com", "whatever123!A"))).Succeeded);

        [Fact]
        public async Task LoginAsync_BannedUser_Fails()
        {
            await SeedUser("banned@x.com", "Secret123!aa", Roles.Banned);
            AuthResult res = await _service.LoginAsync(new LoginRequest("banned@x.com", "Secret123!aa"));
            Assert.False(res.Succeeded);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not-an-email")]
        public async Task LoginAsync_MalformedEmail_Fails(string email) =>
            Assert.False((await _service.LoginAsync(new LoginRequest(email, "Secret123!aa"))).Succeeded);

        [Fact]
        public void LoginAsync_TimingDummyHash_CostsAsMuchAsAStoredPassword()
        {
            string stored = BCrypt.Net.BCrypt.HashPassword("Secret123!aa");

            Assert.Equal(
                BCrypt.Net.BCrypt.InterrogateHash(stored).WorkFactor,
                BCrypt.Net.BCrypt.InterrogateHash(AuthService.TimingDummyHash).WorkFactor);
        }

        // --- RegisterAsync ---

        [Fact]
        public async Task RegisterAsync_NewUser_PersistsAndIssuesTokens()
        {
            _lang.Result = "fr";

            AuthResult res = await _service.RegisterAsync(
                new RegisterRequest("New@User.com", "Secret123!aa", "newbie"), "fr-FR");

            Assert.True(res.Succeeded);
            User stored = await _db.Users.SingleAsync();
            Assert.Equal("new@user.com", stored.Email); // normalisé
            Assert.Equal("fr", stored.PreferredLanguage);
            Assert.True(BCrypt.Net.BCrypt.Verify("Secret123!aa", stored.Password));
            Assert.Contains(_audit.Entries, e => e.action == "REGISTER");
        }

        [Fact]
        public async Task RegisterAsync_DuplicateEmail_Fails()
        {
            await SeedUser("dup@x.com", "Secret123!aa");

            AuthResult res = await _service.RegisterAsync(
                new RegisterRequest("DUP@x.com", "Secret123!aa", "dupuser"), null);

            Assert.False(res.Succeeded);
            Assert.Equal(1, await _db.Users.CountAsync());
        }

        [Theory]
        [InlineData("aaaaaaaaaaaa")]                       // longueur seule, sans complexité
        [InlineData("Aé1!éééééééééééééééééééééééééééééééééééé")] // ≤ 72 caractères mais > 72 octets
        public async Task RegisterAsync_PasswordOutsideThePolicy_IsRefused(string password)
        {
            AuthResult res = await _service.RegisterAsync(
                new RegisterRequest("weak@x.com", password, "weakling"), null);

            Assert.False(res.Succeeded);
            Assert.Equal(0, await _db.Users.CountAsync());
        }

        // --- RefreshAsync ---

        [Fact]
        public async Task RefreshAsync_ValidToken_IssuesNewTokens()
        {
            User user = await SeedUser("ref@x.com", "Secret123!aa");
            string plain = HexaToken.GenerateHexToken(64);
            _db.RefreshTokens.Add(new RefreshToken
            {
                Token = TokenHasher.Hash(plain),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                SessionExpiresAt = DateTime.UtcNow.AddDays(30),
                UserId = user.Id
            });
            await _db.SaveChangesAsync();

            AuthResult res = await _service.RefreshAsync(plain);

            Assert.True(res.Succeeded);
            Assert.Contains(_audit.Entries, e => e.action == "REFRESH");
        }

        [Fact]
        public async Task RefreshAsync_ExpiredToken_Fails()
        {
            User user = await SeedUser("exp@x.com", "Secret123!aa");
            string plain = HexaToken.GenerateHexToken(64);
            _db.RefreshTokens.Add(new RefreshToken
            {
                Token = TokenHasher.Hash(plain),
                ExpiresAt = DateTime.UtcNow.AddDays(-1),
                SessionExpiresAt = DateTime.UtcNow.AddDays(30),
                UserId = user.Id
            });
            await _db.SaveChangesAsync();

            Assert.False((await _service.RefreshAsync(plain)).Succeeded);
        }

        [Fact]
        public async Task RefreshAsync_SessionPastAbsoluteDeadline_Fails_EvenIfTokenStillValid()
        {
            User user = await SeedUser("old@x.com", "Secret123!aa");
            string plain = HexaToken.GenerateHexToken(64);
            _db.RefreshTokens.Add(new RefreshToken
            {
                Token = TokenHasher.Hash(plain),
                ExpiresAt = DateTime.UtcNow.AddDays(5),
                SessionExpiresAt = DateTime.UtcNow.AddMinutes(-1),
                UserId = user.Id
            });
            await _db.SaveChangesAsync();

            Assert.False((await _service.RefreshAsync(plain)).Succeeded);
        }

        [Fact]
        public async Task RefreshAsync_BannedUser_Fails()
        {
            User user = await SeedUser("bn@x.com", "Secret123!aa", Roles.Banned);
            string plain = HexaToken.GenerateHexToken(64);
            _db.RefreshTokens.Add(new RefreshToken
            {
                Token = TokenHasher.Hash(plain),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                SessionExpiresAt = DateTime.UtcNow.AddDays(30),
                UserId = user.Id
            });
            await _db.SaveChangesAsync();

            Assert.False((await _service.RefreshAsync(plain)).Succeeded);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public async Task RefreshAsync_EmptyToken_Fails(string? token) =>
            Assert.False((await _service.RefreshAsync(token)).Succeeded);

        [Fact]
        public async Task RefreshAsync_UnknownToken_Fails() =>
            Assert.False((await _service.RefreshAsync(HexaToken.GenerateHexToken(64))).Succeeded);

        // --- LogoutAsync ---

        [Fact]
        public async Task LogoutAsync_ValidToken_RemovesAndAudits()
        {
            User user = await SeedUser("out@x.com", "Secret123!aa");
            string plain = HexaToken.GenerateHexToken(64);
            _db.RefreshTokens.Add(new RefreshToken
            {
                Token = TokenHasher.Hash(plain),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                SessionExpiresAt = DateTime.UtcNow.AddDays(30),
                UserId = user.Id
            });
            await _db.SaveChangesAsync();

            await _service.LogoutAsync(plain);

            Assert.Equal(0, await _db.RefreshTokens.CountAsync());
            Assert.Contains(_audit.Entries, e => e.action == "LOGOUT");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public async Task LogoutAsync_EmptyToken_IsNoOp(string? token)
        {
            await _service.LogoutAsync(token);
            Assert.DoesNotContain(_audit.Entries, e => e.action == "LOGOUT");
        }

        [Fact]
        public async Task LogoutAsync_UnknownToken_IsNoOp()
        {
            await _service.LogoutAsync(HexaToken.GenerateHexToken(64));
            Assert.DoesNotContain(_audit.Entries, e => e.action == "LOGOUT");
        }

        private sealed class RecordingAsyncAuditLogger : IAsyncAuditLogger
        {
            public List<(string action, int? userId, string message)> Entries { get; } = new();
            public void Log(string action, int? userId, string message) =>
                Entries.Add((action, userId, message));
        }

        private sealed class FakeLanguageResolver : ILanguageResolver
        {
            public string Result { get; set; } = "en";
            public string Resolve(string? a, string? b, string? c) => Result;
            public string FromAcceptLanguage(string? header) => Result;
        }
    }
}
