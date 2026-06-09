using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Messaging;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/messages")]
    [Authorize]
    public class MessagingController : ControllerBase
    {
        private readonly IMessagingService _messaging;

        public MessagingController(IMessagingService messaging)
        {
            _messaging = messaging;
        }

        [HttpPost("conversations")]
        [RateLimit(20, 1)]
        public async Task<IActionResult> StartConversation([FromBody] StartConversationRequest req)
        {
            int actorId = User.GetUserId();
            ServiceResult<ConversationDto> result =
                await _messaging.GetOrCreateConversation(actorId, req.RecipientUserId);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result.Data);
        }

        [HttpGet("conversations")]
        [RateLimit(120, 1)]
        public async Task<IActionResult> ListConversations([FromQuery] int limit = 20, [FromQuery] int offset = 0)
        {
            int actorId = User.GetUserId();
            PagedResult<ConversationDto> page = await _messaging.ListConversations(actorId, limit, offset);
            return Ok(page);
        }

        [HttpGet("conversations/{id:int}")]
        [RateLimit(120, 1)]
        public async Task<IActionResult> ListMessages(int id, [FromQuery] int limit = 30, [FromQuery] int offset = 0)
        {
            int actorId = User.GetUserId();
            ServiceResult<PagedResult<MessageDto>> result =
                await _messaging.ListMessages(actorId, id, limit, offset);

            if (!result.Success)
                return NotFound(ServiceResult.Fail(result.Message));

            return Ok(result.Data);
        }

        [HttpPost]
        [RateLimit(30, 1)]
        public async Task<IActionResult> Send([FromBody] SendMessageRequest req)
        {
            int actorId = User.GetUserId();
            string? actorRole = Roles.RoleOf(User);

            ServiceResult<MessageDto> result =
                await _messaging.SendMessage(actorId, actorRole, req.ConversationId, req.Body);

            if (!result.Success)
            {
                // Le throttle anti-burst est une limite de débit : 429 plutôt que 400,
                // cohérent avec le RateLimitFilter et exploitable par un backoff client.
                if (result.ErrorKind == ServiceErrorKind.RateLimited)
                    return StatusCode(StatusCodes.Status429TooManyRequests, result);

                return BadRequest(result);
            }

            return Ok(result.Data);
        }

        [HttpPost("conversations/{id:int}/read")]
        [RateLimit(60, 1)]
        public async Task<IActionResult> MarkRead(int id)
        {
            int actorId = User.GetUserId();
            int? marked = await _messaging.MarkConversationRead(actorId, id);

            if (marked == null)
                return NotFound(ServiceResult.Fail("Conversation introuvable."));

            return Ok(new { marked = marked.Value });
        }

        [HttpGet("unread-count")]
        [RateLimit(120, 1)]
        public async Task<IActionResult> UnreadCount()
        {
            int actorId = User.GetUserId();
            int count = await _messaging.CountUnread(actorId);
            return Ok(new { count });
        }
    }
}
