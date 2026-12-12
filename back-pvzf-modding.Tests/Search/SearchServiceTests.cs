using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Search;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Search;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Search
{
    /// <summary>
    /// Tests SearchService sur EF InMemory. Le terme est volontairement vide : le filtrage
    /// par <c>EF.Functions.ILike</c> (Npgsql) n'est pas traduisible InMemory, mais la branche
    /// "terme vide" court-circuite ILike — on couvre clamp de limite, périmètre (scope),
    /// langue, et agrégation des tags populaires.
    /// </summary>
    public class SearchServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly RecordingTopicService _topics = new();
        private readonly SearchService _service;

        public SearchServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"search-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _service = new SearchService(_db, _topics);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private async Task SeedTagsOnPublishedTopics()
        {
            int authorId = 1;
            _db.Users.Add(new global::BoilerplateJWT.Domain.Entities.Users.User
            { Id = authorId, Email = "a@x.com", Slug = "a", Username = "a", Password = "x" });

            Tag modding = new() { Name = "modding", Slug = "modding" };
            Tag tools = new() { Name = "tools", Slug = "tools" };
            _db.Tags.AddRange(modding, tools);

            // 2 topics publiés "modding", 1 "tools", 1 draft (exclu)
            Topic t1 = NewTopic("t1", TopicStatus.Published, "fr", authorId);
            Topic t2 = NewTopic("t2", TopicStatus.Published, "fr", authorId);
            Topic t3 = NewTopic("t3", TopicStatus.Published, "en", authorId);
            Topic draft = NewTopic("t4", TopicStatus.Draft, "fr", authorId);
            _db.Topics.AddRange(t1, t2, t3, draft);
            await _db.SaveChangesAsync();

            _db.TopicTags.AddRange(
                new TopicTag { TopicId = t1.Id, TagId = modding.Id },
                new TopicTag { TopicId = t2.Id, TagId = modding.Id },
                new TopicTag { TopicId = t3.Id, TagId = tools.Id },
                new TopicTag { TopicId = draft.Id, TagId = modding.Id }); // draft -> ignoré
            await _db.SaveChangesAsync();
        }

        private static Topic NewTopic(string slug, TopicStatus status, string lang, int authorId) => new()
        {
            Slug = slug,
            Title = slug,
            Type = TopicType.Question,
            Status = status,
            BodyMarkdown = "body",
            Language = lang,
            AuthorId = authorId,
            CreatedAt = DateTime.UtcNow,
            LastActivityAt = DateTime.UtcNow
        };

        [Fact]
        public async Task Search_EmptyQuery_ReturnsNoLessonsNoTopics_ButPopularTags()
        {
            await SeedTagsOnPublishedTopics();

            SearchResult res = await _service.Search(q: "  ", SearchScope.All, language: null, limit: 20);

            Assert.Empty(res.Lessons);
            Assert.Empty(res.Topics);
            // tags populaires globaux : modding (2) avant tools (1)
            Assert.Equal(2, res.Tags.Count);
            Assert.Equal("modding", res.Tags[0].Tag);
            Assert.Equal(2, res.Tags[0].Count);
            Assert.Equal("tools", res.Tags[1].Tag);
        }

        [Fact]
        public async Task Search_EmptyQuery_TagCarriedOnlyByDrafts_IsNeverExposed()
        {
            // La recherche n'a pas d'appelant : elle applique toujours la visibilité anonyme.
            // Un tag porté uniquement par des brouillons ne doit pas fuiter (même son nom).
            await SeedTagsOnPublishedTopics();
            Tag secret = new() { Name = "projet-secret", Slug = "projet-secret" };
            _db.Tags.Add(secret);
            Topic draft = NewTopic("t5", TopicStatus.Draft, "fr", 1);
            Topic archived = NewTopic("t6", TopicStatus.Archived, "fr", 1);
            _db.Topics.AddRange(draft, archived);
            await _db.SaveChangesAsync();
            _db.TopicTags.AddRange(
                new TopicTag { TopicId = draft.Id, TagId = secret.Id },
                new TopicTag { TopicId = archived.Id, TagId = secret.Id });
            await _db.SaveChangesAsync();

            SearchResult res = await _service.Search(q: null, SearchScope.All, language: null, limit: 20);

            Assert.DoesNotContain(res.Tags, t => t.Tag == "projet-secret");
            Assert.Equal(2, res.Tags.Single(t => t.Tag == "modding").Count); // brouillon t4 non compté
        }

        [Fact]
        public async Task Search_LanguageFilter_RestrictsTags()
        {
            await SeedTagsOnPublishedTopics();

            SearchResult res = await _service.Search(q: null, SearchScope.All, language: "fr", limit: 20);

            // seuls les topics fr publiés comptent : modding=2, pas de tools (en)
            Assert.Single(res.Tags);
            Assert.Equal("modding", res.Tags[0].Tag);
        }

        [Fact]
        public async Task Search_TutorialScope_DoesNotReturnTags()
        {
            await SeedTagsOnPublishedTopics();

            SearchResult res = await _service.Search(q: null, SearchScope.Tutorial, language: null, limit: 20);

            Assert.Empty(res.Topics);
            Assert.Empty(res.Tags); // tags rattachés au forum uniquement
        }

        [Fact]
        public async Task Search_ForumScope_DoesNotQueryLessons()
        {
            await SeedTagsOnPublishedTopics();

            SearchResult res = await _service.Search(q: null, SearchScope.Forum, language: null, limit: 20);

            Assert.Empty(res.Lessons);
            Assert.NotEmpty(res.Tags);
        }

        [Theory]
        [InlineData(0)]    // <=0 -> default 20
        [InlineData(-5)]
        [InlineData(999)]  // > 50 -> clamp 50
        [InlineData(20)]
        public async Task Search_ClampsLimit_WithoutThrowing(int limit)
        {
            await SeedTagsOnPublishedTopics();
            // ne doit pas lever : la limite est bornée [1,50] en interne
            SearchResult res = await _service.Search(q: null, SearchScope.All, language: null, limit: limit);
            Assert.NotNull(res);
        }

        [Fact]
        public async Task Search_NoData_ReturnsEmptyResult()
        {
            SearchResult res = await _service.Search(q: null, SearchScope.All, language: null, limit: 20);
            Assert.Empty(res.Lessons);
            Assert.Empty(res.Topics);
            Assert.Empty(res.Tags);
        }

        // ITopicService non exercé quand le terme est vide (SearchTopics court-circuite).
        private sealed class RecordingTopicService : ITopicService
        {
            public Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateTopicRequest req) => throw new NotSupportedException();
            public Task<ServiceResult> Update(int actorId, string? actorRole, int topicId, UpdateTopicRequest req) => throw new NotSupportedException();
            public Task<ServiceResult> Delete(int actorId, string? actorRole, int topicId) => throw new NotSupportedException();
            public Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole) => throw new NotSupportedException();
            public Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId) => throw new NotSupportedException();
            public Task<ServiceResult> Publish(int actorId, int topicId) => throw new NotSupportedException();
            public Task<ServiceResult> Pin(int topicId, bool pinned) => throw new NotSupportedException();
            public Task<ServiceResult> Lock(int topicId, bool locked) => throw new NotSupportedException();
            public Task<ServiceResult> AcceptAnswer(int actorId, string? actorRole, int topicId, int commentId) => throw new NotSupportedException();
            public Task IncrementView(string slug) => throw new NotSupportedException();
            public Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int topicId, string targetSlug) => throw new NotSupportedException();
            public Task<ServiceResult<BookmarkState>> ToggleBookmark(int actorId, string? actorRole, int topicId) => throw new NotSupportedException();
        }
    }
}
