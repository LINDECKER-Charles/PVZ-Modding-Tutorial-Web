using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    public class RefreshServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly RefreshService _service;

        public RefreshServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"refresh-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _service = new RefreshService(_db);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private async Task<User> SeedUser()
        {
            User u = new() { Email = "u@test.local", Slug = "u", Password = "x" };
            _db.Users.Add(u);
            await _db.SaveChangesAsync();
            return u;
        }

        [Fact]
        public async Task RefreshTokenAsync_PersistsHashedToken_AndReturnsPlain()
        {
            User user = await SeedUser();

            string plain = await _service.RefreshTokenAsync(user);

            Assert.Equal(64, plain.Length); // 256 bits hex
            RefreshToken stored = await _db.RefreshTokens.SingleAsync();
            Assert.NotEqual(plain, stored.Token);                 // hash, pas plain
            Assert.Equal(user.Id, stored.UserId);
            Assert.True(stored.ExpiresAt > DateTime.UtcNow.AddDays(6));
        }

        [Fact]
        public async Task RefreshTokenAsync_RotatesExistingToken()
        {
            User user = await SeedUser();
            string first = await _service.RefreshTokenAsync(user);

            // recharge la nav property pour simuler l'état applicatif
            user.RefreshToken = await _db.RefreshTokens.SingleAsync();

            string second = await _service.RefreshTokenAsync(user);

            Assert.NotEqual(first, second);
            // un seul RT subsiste : l'ancien a été supprimé
            Assert.Equal(1, await _db.RefreshTokens.CountAsync());
        }

        [Fact]
        public async Task InvalidateRefreshTokenAsync_RemovesToken()
        {
            User user = await SeedUser();
            await _service.RefreshTokenAsync(user);
            user.RefreshToken = await _db.RefreshTokens.SingleAsync();

            await _service.InvalidateRefreshTokenAsync(user);

            Assert.Equal(0, await _db.RefreshTokens.CountAsync());
        }

        [Fact]
        public async Task InvalidateRefreshTokenAsync_NoToken_IsNoOp()
        {
            User user = await SeedUser();
            await _service.InvalidateRefreshTokenAsync(user); // user.RefreshToken == null
            Assert.Equal(0, await _db.RefreshTokens.CountAsync());
        }
    }
}
