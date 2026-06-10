using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Users
{
    public class SlugServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly SlugService _slug;

        public SlugServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"slug-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _slug = new SlugService(_db);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        // --- Normalize ---

        [Theory]
        [InlineData("Hello World", "hello-world")]
        [InlineData("  Trim Me  ", "trim-me")]
        [InlineData("MAJUSCULES", "majuscules")]
        [InlineData("a_b c-d", "a-b-c-d")]
        [InlineData("multi   spaces", "multi-spaces")]
        [InlineData("collapse---hyphens", "collapse-hyphens")]
        [InlineData("--leading-and-trailing--", "leading-and-trailing")]
        [InlineData("café crème", "cafe-creme")]      // diacritiques retirés
        [InlineData("Étude n°5", "etude-n5")]          // ° supprimé
        [InlineData("dots.and,punct!", "dotsandpunct")]
        public void Normalize_ProducesCleanSlug(string input, string expected) =>
            Assert.Equal(expected, _slug.Normalize(input));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Normalize_NullOrWhitespace_ReturnsEmpty(string? input) =>
            Assert.Equal(string.Empty, _slug.Normalize(input!));

        [Fact]
        public void Normalize_RespectsMaxLength_AndTrimsTrailingHyphen()
        {
            string result = _slug.Normalize("aaaa bbbb cccc", maxLength: 6);
            Assert.True(result.Length <= 6);
            Assert.False(result.EndsWith("-"));
            Assert.Equal("aaaa-b", result); // "aaaa-bbbb-cccc" tronqué à 6
        }

        [Fact]
        public void Normalize_OnlySeparators_ReturnsEmpty() =>
            Assert.Equal(string.Empty, _slug.Normalize("---___   "));

        // --- IsValidUserProvidedSlug ---

        [Theory]
        [InlineData("abc")]
        [InlineData("a-b-c")]
        [InlineData("user123")]
        [InlineData("a1b2c3")]
        [InlineData("valid-slug-name")]
        public void IsValidUserProvidedSlug_Valid_True(string slug) =>
            Assert.True(_slug.IsValidUserProvidedSlug(slug));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("ab")]                 // trop court (< 3)
        [InlineData("-abc")]               // commence par tiret
        [InlineData("abc-")]               // finit par tiret
        [InlineData("a--b")]               // double tiret
        [InlineData("UPPER")]              // majuscules interdites
        [InlineData("with space")]         // espace interdit
        [InlineData("under_score")]        // underscore interdit
        [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // > 30
        public void IsValidUserProvidedSlug_Invalid_False(string? slug) =>
            Assert.False(_slug.IsValidUserProvidedSlug(slug!));

        [Fact]
        public void IsValidUserProvidedSlug_ExactBounds()
        {
            Assert.True(_slug.IsValidUserProvidedSlug(new string('a', 3)));
            Assert.True(_slug.IsValidUserProvidedSlug(new string('a', 30)));
            Assert.False(_slug.IsValidUserProvidedSlug(new string('a', 31)));
        }

        // --- IsSlugTakenAsync ---

        [Fact]
        public async Task IsSlugTakenAsync_EmptySlug_False() =>
            Assert.False(await _slug.IsSlugTakenAsync("  "));

        [Fact]
        public async Task IsSlugTakenAsync_KnownSlug_True()
        {
            await SeedUser("taken-slug");
            Assert.True(await _slug.IsSlugTakenAsync("taken-slug"));
            Assert.False(await _slug.IsSlugTakenAsync("free-slug"));
        }

        [Fact]
        public async Task IsSlugTakenAsync_ExcludesGivenUser()
        {
            int id = await SeedUser("mine");
            // exclu : considéré libre pour cet utilisateur
            Assert.False(await _slug.IsSlugTakenAsync("mine", excludeUserId: id));
            // non exclu : pris
            Assert.True(await _slug.IsSlugTakenAsync("mine", excludeUserId: id + 999));
        }

        // --- GenerateUniqueSlugAsync ---

        [Fact]
        public async Task GenerateUniqueSlugAsync_NoCollision_ReturnsNormalized()
        {
            string slug = await _slug.GenerateUniqueSlugAsync("Hello World");
            Assert.Equal("hello-world", slug);
        }

        [Fact]
        public async Task GenerateUniqueSlugAsync_ShortSeed_IsPaddedToMin()
        {
            string slug = await _slug.GenerateUniqueSlugAsync("a");
            Assert.True(slug.Length >= 3);
            Assert.StartsWith("a", slug);
        }

        [Fact]
        public async Task GenerateUniqueSlugAsync_Collision_AppendsSuffix()
        {
            await SeedUser("hello-world");

            string slug = await _slug.GenerateUniqueSlugAsync("Hello World");

            Assert.NotEqual("hello-world", slug);
            Assert.StartsWith("hello-world-", slug);
            Assert.False(await _slug.IsSlugTakenAsync(slug));
        }

        [Fact]
        public async Task GenerateUniqueSlugAsync_RespectsMaxLength()
        {
            string slug = await _slug.GenerateUniqueSlugAsync(new string('a', 100));
            Assert.True(slug.Length <= 30);
        }

        // --- Slugs d'entités (Topic / Module / Lesson) ---

        [Fact]
        public async Task GenerateUniqueModuleSlugAsync_Collision_AppendsSuffix()
        {
            _db.Modules.Add(new Module
            {
                Slug = "intro",
                Title = "Intro",
                Language = "fr",
                Status = ContentStatus.Published
            });
            await _db.SaveChangesAsync();

            string slug = await _slug.GenerateUniqueModuleSlugAsync("Intro");
            Assert.NotEqual("intro", slug);
            Assert.StartsWith("intro-", slug);
        }

        [Fact]
        public async Task GenerateUniqueModuleSlugAsync_NoCollision_ReturnsNormalized() =>
            Assert.Equal("brand-new", await _slug.GenerateUniqueModuleSlugAsync("Brand New"));

        private async Task<int> SeedUser(string slug)
        {
            User u = new()
            {
                Email = $"{slug}@test.local",
                Slug = slug,
                Username = slug,
                Password = "x"
            };
            _db.Users.Add(u);
            await _db.SaveChangesAsync();
            return u.Id;
        }
    }
}
