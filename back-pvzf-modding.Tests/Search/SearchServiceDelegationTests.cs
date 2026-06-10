using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Search;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Search;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Search
{
    /// <summary>
    /// Couvre les branches "terme non vide" de <see cref="SearchService"/> côté délégation
    /// au <see cref="ITopicService"/> (SearchTopics), incluant la transformation de la requête
    /// (langue null -> AllLanguages, scope Forum/All) et le passage du terme trimé.
    /// La recherche de lessons (ILike) reste non traduisible InMemory : on vérifie que le scope
    /// Tutorial seul ne délègue PAS au topic service.
    /// </summary>
    public sealed class SearchServiceDelegationTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly CapturingTopicService _topics = new();
        private readonly SearchService _service;

        public SearchServiceDelegationTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"search-deleg-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);
            _service = new SearchService(_db, _topics);
        }

        public void Dispose() => _db.Dispose();

        [Fact]
        public async Task ForumScope_WithTerm_DelegatesToTopicService_TrimsAndSetsAllLanguages()
        {
            _topics.Result = new PagedResult<TopicListItem>(
                new[] { Item("hello-world") }, 1, 20, 0);

            SearchResult res = await _service.Search("  hello  ", SearchScope.Forum, language: null, limit: 20);

            Assert.Single(res.Topics);
            Assert.Equal("hello-world", res.Topics[0].Slug);

            Assert.NotNull(_topics.LastQuery);
            Assert.Equal("hello", _topics.LastQuery!.Search);
            Assert.Null(_topics.LastQuery.Language);
            Assert.True(_topics.LastQuery.AllLanguages);
            Assert.Equal(TopicStatus.Published, _topics.LastQuery.Status);
        }

        [Fact]
        public async Task WithLanguage_PassesCanonicalLanguage_AndDisablesAllLanguages()
        {
            _topics.Result = new PagedResult<TopicListItem>(Array.Empty<TopicListItem>(), 0, 20, 0);

            await _service.Search("hi", SearchScope.Forum, language: "FR", limit: 10);

            Assert.NotNull(_topics.LastQuery);
            Assert.Equal("fr", _topics.LastQuery!.Language);
            Assert.False(_topics.LastQuery.AllLanguages);
            Assert.Equal(10, _topics.LastQuery.Limit);
        }

        [Fact]
        public async Task TutorialScope_WithTerm_DoesNotDelegateToTopicService()
        {
            // Scope Tutorial -> wantForum=false : SearchTopics n'est jamais appelé.
            SearchResult res = await _service.Search("anything", SearchScope.Tutorial, language: null, limit: 20);

            Assert.Empty(res.Topics);
            Assert.Null(_topics.LastQuery);
        }

        [Fact]
        public async Task LimitClamp_PropagatedToTopicQuery()
        {
            _topics.Result = new PagedResult<TopicListItem>(Array.Empty<TopicListItem>(), 0, 50, 0);

            await _service.Search("q", SearchScope.All, language: null, limit: 9999);

            Assert.NotNull(_topics.LastQuery);
            Assert.Equal(50, _topics.LastQuery!.Limit); // MaxLimit
        }

        private static TopicListItem Item(string slug) => new(
            Id: 1,
            Slug: slug,
            Title: slug,
            Type: TopicType.Question,
            Excerpt: null,
            Author: new UserPreview(1, "a", "a", null, "USER", null),
            CategoryName: null,
            Tags: Array.Empty<string>(),
            CommentCount: 0,
            ReactionCount: 0,
            IsPinned: false,
            IsLocked: false,
            IsResolved: false,
            CreatedAt: DateTime.UtcNow,
            Language: "en",
            Score: 0);

        private sealed class CapturingTopicService : ITopicService
        {
            public TopicQuery? LastQuery { get; private set; }
            public PagedResult<TopicListItem> Result { get; set; } =
                new(Array.Empty<TopicListItem>(), 0, 20, 0);

            public Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId)
            {
                LastQuery = query;
                return Task.FromResult(Result);
            }

            public Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateTopicRequest req) => throw new NotSupportedException();
            public Task<ServiceResult> Update(int actorId, string? actorRole, int topicId, UpdateTopicRequest req) => throw new NotSupportedException();
            public Task<ServiceResult> Delete(int actorId, string? actorRole, int topicId) => throw new NotSupportedException();
            public Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole) => throw new NotSupportedException();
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
