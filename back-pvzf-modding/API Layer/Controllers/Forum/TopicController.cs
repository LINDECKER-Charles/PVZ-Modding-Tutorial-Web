using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Forum
{
    [ApiController]
    [Route("api/topics")]
    [Authorize]
    public class TopicController : ControllerBase
    {
        private readonly ITopicService _topicService;
        private readonly IVoteService _voteService;

        public TopicController(ITopicService topicService, IVoteService voteService)
        {
            _topicService = topicService;
            _voteService = voteService;
        }

        [HttpGet]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> List([FromQuery] TopicQuery query)
        {
            var page = await _topicService.List(query, TryGetUserId());
            return Ok(page);
        }

        [HttpGet("{slug}")]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> GetBySlug(string slug)
        {
            int? currentUserId = TryGetUserId();
            string? role = Roles.RoleOf(User);

            TopicDetail? topic = await _topicService.GetBySlug(slug, currentUserId, role);
            if (topic == null)
                return NotFound(new { message = "Topic introuvable." });

            // Ne pas gonfler les vues d'un brouillon/archivé (vu seulement par l'auteur/admin).
            if (topic.Status == TopicStatus.Published)
                await _topicService.IncrementView(slug);

            return Ok(topic);
        }

        [HttpPost]
        [RateLimit(10, 1)]
        public async Task<IActionResult> Create([FromBody] CreateTopicRequest req)
        {
            var result = await _topicService.Create(GetUserId(), Roles.RoleOf(User), req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPatch("{id}")]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateTopicRequest req)
        {
            var result = await _topicService.Update(GetUserId(), Roles.RoleOf(User), id, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("{id}")]
        [RateLimit(10, 1)]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _topicService.Delete(GetUserId(), Roles.RoleOf(User), id);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("{id}/publish")]
        [RateLimit(10, 1)]
        public async Task<IActionResult> Publish(int id)
        {
            var result = await _topicService.Publish(GetUserId(), id);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("{id}/pin")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Pin(int id, [FromBody] PinRequest req)
        {
            var result = await _topicService.Pin(id, req.Pinned);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("{id}/lock")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Lock(int id, [FromBody] LockRequest req)
        {
            var result = await _topicService.Lock(id, req.Locked);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("{id}/vote")]
        [RateLimit(60, 1)]
        public async Task<IActionResult> Vote(int id, [FromBody] CastVoteRequest req)
        {
            var result = await _voteService.Cast(GetUserId(), Roles.RoleOf(User), id, req.Value);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("{id}/accept-answer")]
        [RateLimit(20, 1)]
        public async Task<IActionResult> AcceptAnswer(int id, [FromBody] AcceptAnswerRequest req)
        {
            var result = await _topicService.AcceptAnswer(GetUserId(), Roles.RoleOf(User), id, req.CommentId);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("{id}/translations/link")]
        [RateLimit(20, 1)]
        public async Task<IActionResult> LinkTranslation(int id, [FromBody] LinkTopicTranslationRequest req)
        {
            var result = await _topicService.LinkTranslation(GetUserId(), Roles.RoleOf(User), id, req.TargetSlug);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        private int GetUserId()
        {
            int? userId = TryGetUserId();
            if (userId == null)
                throw new UnauthorizedAccessException("Utilisateur non authentifié.");
            return userId.Value;
        }

        private int? TryGetUserId()
        {
            string? raw = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(raw, out int id) ? id : null;
        }
    }
}
