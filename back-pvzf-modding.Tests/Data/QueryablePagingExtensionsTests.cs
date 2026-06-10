using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Data
{
    public class QueryablePagingExtensionsTests : IDisposable
    {
        private readonly AppDbContext _db;

        public QueryablePagingExtensionsTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"paging-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private async Task SeedUsers(int count)
        {
            for (int i = 1; i <= count; i++)
                _db.Users.Add(new global::BoilerplateJWT.Domain.Entities.Users.User
                {
                    Email = $"u{i}@test.local",
                    Slug = $"u{i:D3}",
                    Username = $"u{i:D3}",
                    Password = "x"
                });
            await _db.SaveChangesAsync();
        }

        [Fact]
        public async Task ToPagedResultAsync_FirstPage_ReturnsWindowAndTotal()
        {
            await SeedUsers(25);

            PagedResult<global::BoilerplateJWT.Domain.Entities.Users.User> page = await _db.Users
                .OrderBy(u => u.Slug)
                .ToPagedResultAsync(limit: 10, offset: 0);

            Assert.Equal(25, page.Total);
            Assert.Equal(10, page.Limit);
            Assert.Equal(0, page.Offset);
            Assert.Equal(10, page.Items.Count);
            Assert.Equal("u001", page.Items[0].Slug);
        }

        [Fact]
        public async Task ToPagedResultAsync_MiddlePage_AppliesOffset()
        {
            await SeedUsers(25);

            PagedResult<global::BoilerplateJWT.Domain.Entities.Users.User> page = await _db.Users
                .OrderBy(u => u.Slug)
                .ToPagedResultAsync(limit: 10, offset: 10);

            Assert.Equal(25, page.Total);
            Assert.Equal(10, page.Items.Count);
            Assert.Equal("u011", page.Items[0].Slug);
        }

        [Fact]
        public async Task ToPagedResultAsync_LastPartialPage()
        {
            await SeedUsers(25);

            PagedResult<global::BoilerplateJWT.Domain.Entities.Users.User> page = await _db.Users
                .OrderBy(u => u.Slug)
                .ToPagedResultAsync(limit: 10, offset: 20);

            Assert.Equal(25, page.Total);
            Assert.Equal(5, page.Items.Count); // 21..25
        }

        [Fact]
        public async Task ToPagedResultAsync_OffsetBeyondTotal_ReturnsEmptyButKeepsTotal()
        {
            await SeedUsers(5);

            PagedResult<global::BoilerplateJWT.Domain.Entities.Users.User> page = await _db.Users
                .OrderBy(u => u.Slug)
                .ToPagedResultAsync(limit: 10, offset: 100);

            Assert.Equal(5, page.Total);
            Assert.Empty(page.Items);
        }

        [Fact]
        public async Task ToPagedResultAsync_EmptySource_TotalZero()
        {
            PagedResult<global::BoilerplateJWT.Domain.Entities.Users.User> page = await _db.Users
                .OrderBy(u => u.Slug)
                .ToPagedResultAsync(limit: 10, offset: 0);

            Assert.Equal(0, page.Total);
            Assert.Empty(page.Items);
        }
    }
}
