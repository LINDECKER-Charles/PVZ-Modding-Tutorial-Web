using BoilerplateJWT.API_Layer.Controllers.Search;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Search;
using BoilerplateJWT.Infrastructure.Services.Application.Search;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Search
{
    public class SearchControllerTests
    {
        private sealed class FakeSearchService : ISearchService
        {
            public (string? q, SearchScope scope, string? language, int limit) LastCall;
            public SearchResult Result = new(
                new List<SearchLessonItem>(),
                new List<TopicListItem>(),
                new List<SearchTagItem>());

            public Task<SearchResult> Search(string? q, SearchScope scope, string? language, int limit)
            {
                LastCall = (q, scope, language, limit);
                return Task.FromResult(Result);
            }
        }

        [Fact]
        public async Task Search_ReturnsOk_WithServiceResultAndForwardsParams()
        {
            FakeSearchService svc = new();
            SearchController controller = new(svc);

            IActionResult result = await controller.Search("zombie", SearchScope.Forum, "fr", 5);

            SearchResult body = ControllerTestHelpers.OkValue<SearchResult>(result);
            Assert.Same(svc.Result, body);
            Assert.Equal(("zombie", SearchScope.Forum, "fr", 5), svc.LastCall);
        }

        [Fact]
        public async Task Search_Defaults_AreForwarded()
        {
            FakeSearchService svc = new();
            SearchController controller = new(svc);

            await controller.Search();

            Assert.Equal((null, SearchScope.All, null, 20), svc.LastCall);
        }
    }
}
