using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Admin
{
    /// <summary>
    /// Tests d'<see cref="AdminUserService"/> sur EF InMemory : recherche par email normalisé,
    /// existence, rôle, suppression et liste des SuperAdmins.
    /// </summary>
    public sealed class AdminUserServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly AdminUserService _service;

        public AdminUserServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"adminuser-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _service = new AdminUserService(_db);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private User Seed(int id, string slug, string role = Roles.User)
        {
            User u = new() { Id = id, Email = $"{slug}@t.local", Slug = slug, Username = slug, Password = "x", Role = role };
            _db.Users.Add(u);
            _db.SaveChanges();
            return u;
        }

        [Fact]
        public async Task FindByNormalizedEmail_ReturnsMatch()
        {
            Seed(1, "alice");
            User? found = await _service.FindTrackedByNormalizedEmailAsync("alice@t.local");
            Assert.NotNull(found);
            Assert.Equal(1, found!.Id);
        }

        [Fact]
        public async Task FindByNormalizedEmail_NoMatch_ReturnsNull()
        {
            Assert.Null(await _service.FindTrackedByNormalizedEmailAsync("ghost@t.local"));
        }

        [Fact]
        public async Task Exists_TrueFalse()
        {
            Seed(1, "alice");
            Assert.True(await _service.ExistsAsync(1));
            Assert.False(await _service.ExistsAsync(999));
        }

        [Fact]
        public async Task GetRole_ReturnsRole_OrNull()
        {
            Seed(1, "mod", Roles.Moderateur);
            Assert.Equal(Roles.Moderateur, await _service.GetRoleAsync(1));
            Assert.Null(await _service.GetRoleAsync(999));
        }

        [Fact]
        public async Task Delete_RemovesUser()
        {
            User u = Seed(1, "todelete");
            await _service.DeleteAsync(u);
            Assert.False(await _db.Users.AnyAsync(x => x.Id == 1));
        }

        [Fact]
        public async Task GetSuperAdminIds_ReturnsOnlySuperAdmins()
        {
            Seed(1, "user");
            Seed(2, "sa1", Roles.SuperAdmin);
            Seed(3, "sa2", Roles.SuperAdmin);
            Seed(4, "admin", Roles.Admin);

            List<int> ids = await _service.GetSuperAdminIdsAsync();
            Assert.Equal(new[] { 2, 3 }, ids.OrderBy(x => x));
        }

        [Fact]
        public async Task SaveChanges_PersistsTrackedMutations()
        {
            User u = Seed(1, "mut");
            u.Username = "renamed";
            await _service.SaveChangesAsync();
            Assert.Equal("renamed", (await _db.Users.AsNoTracking().SingleAsync(x => x.Id == 1)).Username);
        }
    }
}
