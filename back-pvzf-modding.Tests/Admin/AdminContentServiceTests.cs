using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Admin
{
    /// <summary>
    /// Tests d'<see cref="AdminContentService"/> sur EF InMemory : flux fusionné topics+commentaires
    /// d'un utilisateur (tri date desc, total, pagination, excerpt), soft-delete idempotent par type,
    /// et dashboard de modération (teamDrafts vs needsReview = exclut l'admin appelant).
    /// </summary>
    public sealed class AdminContentServiceTests : IDisposable
    {
        private const int AdminId = 1;
        private const int AuthorId = 2;
        private const int OtherId = 3;

        private readonly AppDbContext _db;
        private readonly AdminContentService _service;

        public AdminContentServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"admincontent-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _db.Users.AddRange(
                NewUser(AdminId, "admin", Roles.Admin),
                NewUser(AuthorId, "author"),
                NewUser(OtherId, "other"));
            _db.SaveChanges();
            _service = new AdminContentService(_db);
        }

        private static User NewUser(int id, string slug, string role = Roles.User) => new()
        {
            Id = id, Email = $"{slug}@t", Slug = slug, Username = slug, Password = "x", Role = role
        };

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private Topic SeedTopic(int authorId, DateTime createdAt, bool deleted = false, TopicStatus status = TopicStatus.Published, string? body = null)
        {
            Topic t = new()
            {
                Slug = $"t-{Guid.NewGuid():N}", Title = "Titre", Type = TopicType.Question, Status = status,
                Language = "en", BodyMarkdown = body ?? "corps", AuthorId = authorId, IsDeleted = deleted,
                CreatedAt = createdAt, LastActivityAt = createdAt
            };
            _db.Topics.Add(t);
            _db.SaveChanges();
            return t;
        }

        private Comment SeedComment(int topicId, int authorId, DateTime createdAt, bool deleted = false)
        {
            Comment c = new() { TopicId = topicId, AuthorId = authorId, BodyMarkdown = "comm", IsDeleted = deleted, CreatedAt = createdAt };
            _db.Comments.Add(c);
            _db.SaveChanges();
            return c;
        }

        private Lesson SeedDraftLesson(int authorId)
        {
            Module m = new() { Slug = $"m-{Guid.NewGuid():N}", Title = "Mod", Language = "en", AuthorId = authorId, Status = ContentStatus.Draft, CreatedAt = DateTime.UtcNow };
            _db.Modules.Add(m);
            _db.SaveChanges();
            Lesson l = new()
            {
                ModuleId = m.Id, Slug = $"l-{Guid.NewGuid():N}", Title = "Lesson", BodyMarkdown = "b",
                Language = "en", Status = ContentStatus.Draft, AuthorId = authorId, CreatedAt = DateTime.UtcNow
            };
            _db.Lessons.Add(l);
            _db.SaveChanges();
            return l;
        }

        // ---- GetUserContent ----

        [Fact]
        public async Task GetUserContent_MergesAndOrdersByDateDesc()
        {
            Topic t = SeedTopic(AuthorId, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            SeedComment(t.Id, AuthorId, new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));
            SeedTopic(AuthorId, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));

            PagedResult<AdminUserContentItem> page = await _service.GetUserContent(AuthorId, 1, 20);

            Assert.Equal(3, page.Total);
            Assert.Equal("comment", page.Items[0].Type); // mars = plus récent
        }

        [Fact]
        public async Task GetUserContent_Pagination_ReturnsWindow()
        {
            for (int i = 0; i < 5; i++)
                SeedTopic(AuthorId, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(i));

            PagedResult<AdminUserContentItem> page = await _service.GetUserContent(AuthorId, 2, 2);
            Assert.Equal(5, page.Total);
            Assert.Equal(2, page.Items.Count);
            Assert.Equal(2, page.Offset);
        }

        [Fact]
        public async Task GetUserContent_TruncatesLongBodyToExcerpt()
        {
            string longBody = new('x', 400);
            SeedTopic(AuthorId, DateTime.UtcNow, body: longBody);

            PagedResult<AdminUserContentItem> page = await _service.GetUserContent(AuthorId, 1, 20);
            Assert.Equal(280, page.Items[0].Excerpt.Length); // ExcerptLength
        }

        [Fact]
        public async Task GetUserContent_ExposesDeletedFlag()
        {
            SeedTopic(AuthorId, DateTime.UtcNow, deleted: true);
            PagedResult<AdminUserContentItem> page = await _service.GetUserContent(AuthorId, 1, 20);
            Assert.True(page.Items[0].IsDeleted);
        }

        // ---- SoftDelete ----

        [Fact]
        public async Task SoftDelete_Topic_SetsDeleted_AndIsIdempotent()
        {
            Topic t = SeedTopic(AuthorId, DateTime.UtcNow);
            Assert.True(await _service.SoftDelete(AdminContentType.Topic, t.Id));
            Assert.True((await _db.Topics.SingleAsync(x => x.Id == t.Id)).IsDeleted);

            Assert.True(await _service.SoftDelete(AdminContentType.Topic, t.Id)); // déjà supprimé -> true
        }

        [Fact]
        public async Task SoftDelete_Comment_SetsDeleted()
        {
            Topic t = SeedTopic(AuthorId, DateTime.UtcNow);
            Comment c = SeedComment(t.Id, AuthorId, DateTime.UtcNow);
            Assert.True(await _service.SoftDelete(AdminContentType.Comment, c.Id));
            Assert.True((await _db.Comments.SingleAsync(x => x.Id == c.Id)).IsDeleted);
        }

        [Fact]
        public async Task SoftDelete_Missing_ReturnsFalse()
        {
            Assert.False(await _service.SoftDelete(AdminContentType.Topic, 999));
            Assert.False(await _service.SoftDelete(AdminContentType.Comment, 999));
        }

        // ---- Moderation dashboard ----

        [Fact]
        public async Task GetModerationDashboard_TeamDraftsIncludeAll_NeedsReviewExcludesActor()
        {
            SeedDraftLesson(AdminId);   // rédigé par l'admin appelant
            SeedDraftLesson(OtherId);   // rédigé par un autre
            SeedTopic(AdminId, DateTime.UtcNow, status: TopicStatus.Draft);
            SeedTopic(OtherId, DateTime.UtcNow, status: TopicStatus.Draft);
            SeedTopic(OtherId, DateTime.UtcNow, status: TopicStatus.Published); // pas un brouillon -> exclu

            AdminModerationDashboard dash = await _service.GetModerationDashboard(AdminId);

            Assert.Equal(2, dash.TeamDrafts.Lessons.Count);
            Assert.Equal(2, dash.TeamDrafts.Topics.Count);

            // needsReview : seulement ceux rédigés par d'autres que l'admin appelant.
            Assert.Single(dash.NeedsReview.Lessons);
            Assert.Single(dash.NeedsReview.Topics);
        }

        [Fact]
        public async Task GetModerationDashboard_IgnoresDeletedDraftTopics()
        {
            SeedTopic(OtherId, DateTime.UtcNow, deleted: true, status: TopicStatus.Draft);
            AdminModerationDashboard dash = await _service.GetModerationDashboard(AdminId);
            Assert.Empty(dash.TeamDrafts.Topics);
        }
    }
}
