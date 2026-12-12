using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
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
    public class SecurityServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly SecurityService _service;
        private readonly FakeBackgroundQueue _queue = new();
        private readonly RecordingAuditLogger _audit = new();

        public SecurityServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"security-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);

            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["App:BaseUrl"] = "https://app.test",
                    ["App:Name"] = "PVZF"
                })
                .Build();

            IServiceScopeFactory scopeFactory = new ServiceCollection().BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>();

            _service = new SecurityService(_db, config, _queue, scopeFactory, _audit, SessionRevokers.Real(_db, _audit));
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private async Task<User> SeedUser(string email)
        {
            User u = new()
            {
                Email = email,
                Slug = email.Split('@')[0],
                Username = email.Split('@')[0],
                Password = BCrypt.Net.BCrypt.HashPassword("OldPass123!aa")
            };
            _db.Users.Add(u);
            await _db.SaveChangesAsync();
            return u;
        }

        // --- IsEmailTakenAsync ---

        [Fact]
        public async Task IsEmailTakenAsync_Existing_True()
        {
            await SeedUser("taken@x.com");
            Assert.True(await _service.IsEmailTakenAsync("TAKEN@x.com")); // normalisation
        }

        [Fact]
        public async Task IsEmailTakenAsync_Free_False() =>
            Assert.False(await _service.IsEmailTakenAsync("free@x.com"));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task IsEmailTakenAsync_InvalidEmail_False(string? email) =>
            Assert.False(await _service.IsEmailTakenAsync(email));

        // --- RequestPasswordResetAsync ---

        [Fact]
        public async Task RequestPasswordResetAsync_KnownUser_EnqueuesWork()
        {
            await SeedUser("reset@x.com");
            await _service.RequestPasswordResetAsync("reset@x.com");
            Assert.Equal(1, _queue.Count);
        }

        [Fact]
        public async Task RequestPasswordResetAsync_UnknownUser_DoesNotEnqueue()
        {
            await _service.RequestPasswordResetAsync("ghost@x.com");
            Assert.Equal(0, _queue.Count);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task RequestPasswordResetAsync_InvalidEmail_DoesNotEnqueue(string? email)
        {
            await _service.RequestPasswordResetAsync(email);
            Assert.Equal(0, _queue.Count);
        }

        // --- ResetPasswordAsync ---

        [Fact]
        public async Task ResetPasswordAsync_ValidToken_UpdatesPasswordAndConsumesToken()
        {
            User user = await SeedUser("rp@x.com");
            string plain = HexaToken.GenerateHexToken(64);
            _db.ResetTokens.Add(new ResetToken
            {
                Token = TokenHasher.Hash(plain),
                UserId = user.Id,
                User = user,
                ExpirationDate = DateTime.UtcNow.AddMinutes(10)
            });
            await _db.SaveChangesAsync();

            PasswordResetResult res = await _service.ResetPasswordAsync(
                new ResetPasswordRequest(plain, "NewSecret123!aa"));

            Assert.True(res.Succeeded);
            User updated = await _db.Users.SingleAsync();
            Assert.True(BCrypt.Net.BCrypt.Verify("NewSecret123!aa", updated.Password));
            Assert.Equal(0, await _db.ResetTokens.CountAsync()); // token consommé
            Assert.Contains(_audit.Entries, e => e.action == "RESET_PASSWORD_COMPLETED");
        }

        [Fact]
        public async Task ResetPasswordAsync_ExpiredToken_Fails()
        {
            User user = await SeedUser("ex@x.com");
            string plain = HexaToken.GenerateHexToken(64);
            _db.ResetTokens.Add(new ResetToken
            {
                Token = TokenHasher.Hash(plain),
                UserId = user.Id,
                User = user,
                ExpirationDate = DateTime.UtcNow.AddMinutes(-1)
            });
            await _db.SaveChangesAsync();

            PasswordResetResult res = await _service.ResetPasswordAsync(
                new ResetPasswordRequest(plain, "NewSecret123!aa"));

            Assert.False(res.Succeeded);
            // token expiré non consommé / password inchangé
            User u = await _db.Users.SingleAsync();
            Assert.True(BCrypt.Net.BCrypt.Verify("OldPass123!aa", u.Password));
        }

        [Fact]
        public async Task ResetPasswordAsync_UnknownToken_Fails()
        {
            PasswordResetResult res = await _service.ResetPasswordAsync(
                new ResetPasswordRequest(HexaToken.GenerateHexToken(64), "NewSecret123!aa"));
            Assert.False(res.Succeeded);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task ResetPasswordAsync_EmptyToken_Fails(string? token) =>
            Assert.False((await _service.ResetPasswordAsync(
                new ResetPasswordRequest(token!, "NewSecret123!aa"))).Succeeded);

        [Theory]
        [InlineData("short")]              // < 12
        [InlineData("alllowercase1!")]     // pas de majuscule
        [InlineData("NoSpecialChar123")]   // pas de spécial
        public async Task ResetPasswordAsync_WeakPassword_FailsPolicy(string weak)
        {
            // token valide mais mot de passe rejeté par la policy AVANT lookup token
            PasswordResetResult res = await _service.ResetPasswordAsync(
                new ResetPasswordRequest(HexaToken.GenerateHexToken(64), weak));
            Assert.False(res.Succeeded);
        }

        private sealed class FakeBackgroundQueue : IBackgroundTaskQueue
        {
            private readonly List<Func<CancellationToken, Task>> _items = new();
            public int Count => _items.Count;
            public void Enqueue(Func<CancellationToken, Task> workItem) => _items.Add(workItem);
            public Task<Func<CancellationToken, Task>> DequeueAsync(CancellationToken ct) =>
                throw new NotSupportedException();
        }

        private sealed class RecordingAuditLogger : IAuditLogger
        {
            public List<(string action, int? userId, string message)> Entries { get; } = new();
            public Task LogAsync(string action, int? userId, string message)
            {
                Entries.Add((action, userId, message));
                return Task.CompletedTask;
            }
            public Task LogAsync(AuditLogEntry entry)
            {
                Entries.Add((entry.Action, entry.UserId, entry.Message ?? string.Empty));
                return Task.CompletedTask;
            }
        }
    }
}
