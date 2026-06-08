using BoilerplateJWT.API_Layer.Dtos.Search;
using BoilerplateJWT.Infrastructure.Services.Application.Search;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Search
{
    [ApiController]
    [Route("api/search")]
    [AllowAnonymous]
    public class SearchController : ControllerBase
    {
        private readonly ISearchService _searchService;

        public SearchController(ISearchService searchService)
        {
            _searchService = searchService;
        }

        [HttpGet]
        [RateLimit(120, 1)]
        public async Task<IActionResult> Search(
            [FromQuery] string? q = null,
            [FromQuery] SearchScope scope = SearchScope.All,
            [FromQuery] string? language = null,
            [FromQuery] int limit = 20)
        {
            SearchResult result = await _searchService.Search(q, scope, language, limit);
            return Ok(result);
        }
    }
}
