using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Users
{
    /// <summary>
    /// Couvre <see cref="UserRepository"/> : requête admin paginée/filtrée
    /// (search, role, verified, clamps de pagination) et lookups par email/slug
    /// avec normalisation. DbContext InMemory isolé par GUID.
    /// </summary>
    public sealed class UserRepositoryTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly UserRepository _repo;

        public UserRepositoryTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"user-repo-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _repo = new UserRepository(_db);
        }

        public void Dispose() => _db.Dispose();

        private User Seed(
            int id, string email, string? username, string role = Roles.User,
            bool verified = false, DateTime? createdAt = null)
        {
            User u = new()
            {
                Id = id,
                Email = email,
                Username = username,
                Slug = $"user-{id}",
                Password = "x",
                Role = role,
                IsVerified = verified,
                PreferredLanguage = "en",
                CreatedAt = createdAt ?? DateTime.UtcNow
            };
            _db.Users.Add(u);
            _db.SaveChanges();
            return u;
        }

        private static AdminUsersQuery Query(
            int limit = 20, int offset = 0, string? search = null, string? role = null, bool? verified = null) =>
            new(limit, offset, search, role, verified);

        // ----------------------------- GetAllForAdminAsync -----------------------------

        [Fact]
        public async Task GetAllForAdmin_NoFilters_ReturnsAllOrderedById()
        {
            Seed(2, "b@x.com", "bob");
            Seed(1, "a@x.com", "alice");

            PagedResult<UsersInfo> result = await _repo.GetAllForAdminAsync(Query());

            Assert.Equal(2, result.Total);
            Assert.Equal(1, result.Items[0].Id);
            Assert.Equal(2, result.Items[1].Id);
        }

        [Fact]
        public async Task GetAllForAdmin_Search_MatchesEmailOrUsername_CaseInsensitive()
        {
            Seed(1, "alice@x.com", "Alice");
            Seed(2, "bob@y.com", "Bobby");
            Seed(3, "carol@x.com", null);

            PagedResult<UsersInfo> byEmail = await _repo.GetAllForAdminAsync(Query(search: "X.COM"));
            Assert.Equal(2, byEmail.Total);

            PagedResult<UsersInfo> byUsername = await _repo.GetAllForAdminAsync(Query(search: "bobby"));
            UsersInfo only = Assert.Single(byUsername.Items);
            Assert.Equal(2, only.Id);
        }

        [Fact]
        public async Task GetAllForAdmin_Search_NullUsername_NotMatchedButNoError()
        {
            Seed(1, "alice@x.com", null);

            PagedResult<UsersInfo> result = await _repo.GetAllForAdminAsync(Query(search: "zzz"));
            Assert.Equal(0, result.Total);
        }

        [Fact]
        public async Task GetAllForAdmin_RoleFilter_NormalizedToUpper()
        {
            Seed(1, "a@x.com", "a", Roles.Admin);
            Seed(2, "b@x.com", "b", Roles.User);

            PagedResult<UsersInfo> result = await _repo.GetAllForAdminAsync(Query(role: "admin"));
            UsersInfo only = Assert.Single(result.Items);
            Assert.Equal(Roles.Admin, only.Role);
        }

        [Fact]
        public async Task GetAllForAdmin_VerifiedFilter_Both()
        {
            Seed(1, "a@x.com", "a", verified: true);
            Seed(2, "b@x.com", "b", verified: false);

            PagedResult<UsersInfo> verified = await _repo.GetAllForAdminAsync(Query(verified: true));
            Assert.Equal(1, Assert.Single(verified.Items).Id);

            PagedResult<UsersInfo> unverified = await _repo.GetAllForAdminAsync(Query(verified: false));
            Assert.Equal(2, Assert.Single(unverified.Items).Id);
        }

        [Fact]
        public async Task GetAllForAdmin_Pagination_OffsetAndLimit()
        {
            for (int i = 1; i <= 5; i++) Seed(i, $"u{i}@x.com", $"u{i}");

            PagedResult<UsersInfo> page = await _repo.GetAllForAdminAsync(Query(limit: 2, offset: 2));

            Assert.Equal(5, page.Total);
            Assert.Equal(2, page.Items.Count);
            Assert.Equal(3, page.Items[0].Id);
            Assert.Equal(2, page.Limit);
            Assert.Equal(2, page.Offset);
        }

        [Fact]
        public async Task GetAllForAdmin_NonPositiveLimit_DefaultsTo20()
        {
            Seed(1, "a@x.com", "a");
            PagedResult<UsersInfo> page = await _repo.GetAllForAdminAsync(Query(limit: 0));
            Assert.Equal(20, page.Limit);
        }

        [Fact]
        public async Task GetAllForAdmin_LimitAboveMax_ClampedTo100()
        {
            Seed(1, "a@x.com", "a");
            PagedResult<UsersInfo> page = await _repo.GetAllForAdminAsync(Query(limit: 5000));
            Assert.Equal(100, page.Limit);
        }

        [Fact]
        public async Task GetAllForAdmin_NegativeOffset_ClampedToZero()
        {
            Seed(1, "a@x.com", "a");
            PagedResult<UsersInfo> page = await _repo.GetAllForAdminAsync(Query(offset: -10));
            Assert.Equal(0, page.Offset);
        }

        // ----------------------------- GetByEmailForAdminAsync -----------------------------

        [Fact]
        public async Task GetByEmailForAdmin_Found_ReturnsProjection()
        {
            Seed(7, "found@x.com", "found", Roles.Moddeur, verified: true);

            UsersInfo? info = await _repo.GetByEmailForAdminAsync("  FOUND@X.COM ");

            Assert.NotNull(info);
            Assert.Equal(7, info!.Id);
            Assert.Equal(Roles.Moddeur, info.Role);
            Assert.True(info.IsVerified);
        }

        [Fact]
        public async Task GetByEmailForAdmin_NotFound_ReturnsNull()
        {
            Assert.Null(await _repo.GetByEmailForAdminAsync("missing@x.com"));
        }

        [Fact]
        public async Task GetByEmailForAdmin_BlankEmail_ReturnsNull()
        {
            Seed(1, "a@x.com", "a");
            Assert.Null(await _repo.GetByEmailForAdminAsync("   "));
        }

        // ----------------------------- FindByEmailAsync -----------------------------

        [Fact]
        public async Task FindByEmail_NormalizesAndReturnsEntity()
        {
            Seed(3, "casing@x.com", "c");

            User? u = await _repo.FindByEmailAsync("Casing@X.com");

            Assert.NotNull(u);
            Assert.Equal(3, u!.Id);
        }

        [Fact]
        public async Task FindByEmail_NotFound_ReturnsNull()
        {
            Assert.Null(await _repo.FindByEmailAsync("nope@x.com"));
        }

        // ----------------------------- FindBySlugAsync -----------------------------

        [Fact]
        public async Task FindBySlug_NormalizesCaseAndTrims()
        {
            Seed(9, "s@x.com", "s");
            // Slug seedé = "user-9".
            User? u = await _repo.FindBySlugAsync("  USER-9 ");

            Assert.NotNull(u);
            Assert.Equal(9, u!.Id);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task FindBySlug_BlankInput_ReturnsNull(string? slug)
        {
            Seed(1, "a@x.com", "a");
            Assert.Null(await _repo.FindBySlugAsync(slug!));
        }

        [Fact]
        public async Task FindBySlug_NotFound_ReturnsNull()
        {
            Assert.Null(await _repo.FindBySlugAsync("ghost"));
        }
    }
}
