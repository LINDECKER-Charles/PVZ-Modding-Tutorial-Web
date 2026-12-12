using BoilerplateJWT.API_Layer.Dtos.Seo;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Seo;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Seo
{
    /// <summary>
    /// Tests de <see cref="SeoInventoryService"/> (feature 09) : seuls les contenus publiquement
    /// atteignables alimentent le sitemap — modules publiés, mini-cours publiés d'un module publié
    /// (un mini-cours publié dans un module brouillon est exclu), topics publiés non supprimés et
    /// non masqués. Vérifie aussi la projection (type / slug / langue / groupe de traduction) et
    /// la date de dernière modification visible (<c>UpdatedAt ?? CreatedAt</c>, étendue aux
    /// mini-cours publiés d'un module et aux commentaires visibles d'un sujet).
    /// </summary>
    public sealed class SeoInventoryServiceTests : IDisposable
    {
        private const int AuthorId = 1;

        private readonly AppDbContext _db;
        private readonly SeoInventoryService _service;

        public SeoInventoryServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"seo-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);

            _db.Users.Add(new User
            {
                Id = AuthorId,
                Email = "author@test.local",
                Slug = "author",
                Username = "author",
                Password = "x",
                Role = Roles.Moddeur
            });
            _db.SaveChanges();

            _service = new SeoInventoryService(_db);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        // ----------------------------- Seeds -----------------------------

        private Module SeedModule(
            string slug, ContentStatus status, string lang = "en",
            DateTime? createdAt = null, DateTime? updatedAt = null)
        {
            Module module = new()
            {
                Slug = slug,
                Title = $"Module {slug}",
                Order = 0,
                Status = status,
                Language = lang,
                AuthorId = AuthorId,
                CreatedAt = createdAt ?? DateTime.UtcNow,
                UpdatedAt = updatedAt
            };
            _db.Modules.Add(module);
            _db.SaveChanges();
            return module;
        }

        private Lesson SeedLesson(
            Module module, string slug, ContentStatus status, string lang = "en",
            DateTime? createdAt = null, DateTime? updatedAt = null)
        {
            Lesson lesson = new()
            {
                ModuleId = module.Id,
                Slug = slug,
                Title = $"Lesson {slug}",
                BodyMarkdown = string.Empty,
                Order = 0,
                Status = status,
                Language = lang,
                AuthorId = AuthorId,
                CreatedAt = createdAt ?? DateTime.UtcNow,
                UpdatedAt = updatedAt
            };
            _db.Lessons.Add(lesson);
            _db.SaveChanges();
            return lesson;
        }

        private Topic SeedTopic(
            string slug, TopicStatus status, string lang = "en",
            bool isDeleted = false, int? hiddenBy = null, Guid? group = null)
        {
            DateTime now = DateTime.UtcNow;
            Topic topic = new()
            {
                Slug = slug,
                Title = $"Topic {slug}",
                Type = TopicType.Question,
                Status = status,
                Language = lang,
                BodyMarkdown = "corps",
                AuthorId = AuthorId,
                IsDeleted = isDeleted,
                HiddenByUserId = hiddenBy,
                TranslationGroupId = group,
                CreatedAt = now,
                LastActivityAt = now
            };
            _db.Topics.Add(topic);
            _db.SaveChanges();
            return topic;
        }

        private void SeedComment(Topic topic, DateTime createdAt, bool isDeleted = false, int? hiddenBy = null)
        {
            _db.Comments.Add(new Comment
            {
                TopicId = topic.Id,
                AuthorId = AuthorId,
                BodyMarkdown = "réponse",
                IsDeleted = isDeleted,
                HiddenByUserId = hiddenBy,
                CreatedAt = createdAt
            });
            _db.SaveChanges();
        }

        // ----------------------------- Modules -----------------------------

        [Fact]
        public async Task Inventory_EmptyDatabase_ReturnsEmpty()
        {
            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();
            Assert.Empty(inventory);
        }

        [Fact]
        public async Task Inventory_PublishedModule_Included_DraftExcluded()
        {
            SeedModule("published", ContentStatus.Published, lang: "fr");
            SeedModule("draft", ContentStatus.Draft);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            SitemapInventoryItem item = Assert.Single(inventory);
            Assert.Equal("module", item.Type);
            Assert.Equal("published", item.Slug);
            Assert.Equal("fr", item.Language);
        }

        [Fact]
        public async Task Inventory_Module_UpdatedAtFallsBackToCreatedAt()
        {
            DateTime created = new(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
            DateTime updated = new(2026, 2, 20, 0, 0, 0, DateTimeKind.Utc);
            SeedModule("no-update", ContentStatus.Published, createdAt: created, updatedAt: null);
            SeedModule("with-update", ContentStatus.Published, createdAt: created, updatedAt: updated);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            Assert.Equal(created, inventory.Single(i => i.Slug == "no-update").UpdatedAt);
            Assert.Equal(updated, inventory.Single(i => i.Slug == "with-update").UpdatedAt);
        }

        [Fact]
        public async Task Inventory_Module_LastModifiedIncludesLatestPublishedLesson()
        {
            DateTime created = new(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
            DateTime lessonUpdated = new(2026, 3, 5, 0, 0, 0, DateTimeKind.Utc);
            DateTime draftUpdated = new(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            Module module = SeedModule("mod-dates", ContentStatus.Published, createdAt: created);
            SeedLesson(module, "published-lesson", ContentStatus.Published,
                createdAt: created, updatedAt: lessonUpdated);
            // Un brouillon n'est pas visible sur la page du module : sans effet sur lastmod.
            SeedLesson(module, "draft-lesson", ContentStatus.Draft,
                createdAt: created, updatedAt: draftUpdated);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            Assert.Equal(lessonUpdated, inventory.Single(i => i.Type == "module").UpdatedAt);
        }

        // ----------------------------- Leçons (gating par module) -----------------------------

        [Fact]
        public async Task Inventory_PublishedLessonOfPublishedModule_Included()
        {
            Module module = SeedModule("mod", ContentStatus.Published);
            SeedLesson(module, "lesson-ok", ContentStatus.Published, lang: "en");

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            SitemapInventoryItem lesson = Assert.Single(inventory, i => i.Type == "lesson");
            Assert.Equal("lesson-ok", lesson.Slug);
            Assert.Null(lesson.TranslationGroupId);
        }

        [Fact]
        public async Task Inventory_PublishedLessonOfDraftModule_Excluded()
        {
            // Un mini-cours publié dans un module brouillon n'est pas atteignable publiquement.
            Module draftModule = SeedModule("hidden-mod", ContentStatus.Draft);
            SeedLesson(draftModule, "unreachable", ContentStatus.Published);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            Assert.DoesNotContain(inventory, i => i.Type == "lesson");
        }

        [Fact]
        public async Task Inventory_DraftLessonOfPublishedModule_Excluded()
        {
            Module module = SeedModule("mod-pub", ContentStatus.Published);
            SeedLesson(module, "draft-lesson", ContentStatus.Draft);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            Assert.DoesNotContain(inventory, i => i.Type == "lesson");
        }

        // ----------------------------- Topics -----------------------------

        [Fact]
        public async Task Inventory_PublishedTopic_Included()
        {
            SeedTopic("topic-ok", TopicStatus.Published, lang: "fr");

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            SitemapInventoryItem topic = Assert.Single(inventory);
            Assert.Equal("topic", topic.Type);
            Assert.Equal("topic-ok", topic.Slug);
            Assert.Equal("fr", topic.Language);
        }

        [Fact]
        public async Task Inventory_DraftDeletedOrHiddenTopics_Excluded()
        {
            SeedTopic("draft", TopicStatus.Draft);
            SeedTopic("deleted", TopicStatus.Published, isDeleted: true);
            SeedTopic("hidden", TopicStatus.Published, hiddenBy: AuthorId);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            Assert.Empty(inventory);
        }

        [Fact]
        public async Task Inventory_Topic_LastModifiedIncludesLatestVisibleComment()
        {
            Topic topic = SeedTopic("discussed", TopicStatus.Published);
            DateTime visible = topic.CreatedAt.AddDays(2);
            SeedComment(topic, visible);
            // Commentaires supprimés ou masqués : invisibles sur la page, sans effet.
            SeedComment(topic, topic.CreatedAt.AddDays(5), isDeleted: true);
            SeedComment(topic, topic.CreatedAt.AddDays(6), hiddenBy: AuthorId);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            Assert.Equal(visible, Assert.Single(inventory).UpdatedAt);
        }

        [Fact]
        public async Task Inventory_Topic_WithoutComment_UsesOwnDate()
        {
            Topic topic = SeedTopic("quiet", TopicStatus.Published);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            Assert.Equal(topic.CreatedAt, Assert.Single(inventory).UpdatedAt);
        }

        // ----------------------------- Agrégation -----------------------------

        [Fact]
        public async Task Inventory_CombinesAllThreeContentTypes()
        {
            Module module = SeedModule("m", ContentStatus.Published);
            SeedLesson(module, "l", ContentStatus.Published);
            SeedTopic("t", TopicStatus.Published);

            IReadOnlyList<SitemapInventoryItem> inventory = await _service.GetInventory();

            Assert.Equal(3, inventory.Count);
            Assert.Single(inventory, i => i.Type == "module");
            Assert.Single(inventory, i => i.Type == "lesson");
            Assert.Single(inventory, i => i.Type == "topic");
        }
    }
}
