using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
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
        private readonly IReportService _reportService;

        public MessagingController(IMessagingService messaging, IReportService reportService)
        {
            _messaging = messaging;
            _reportService = reportService;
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

        /// <summary>
        /// Envoie une PHOTO dans une conversation (multipart). Validation, optimisation WebP + variantes
        /// et persistance déléguées au service (sécurité 100 % serveur : appartenance, BANNED, taille,
        /// format magic-number, anti-burst). Push SignalR temps réel au destinataire. RateLimit dédié
        /// (upload plus coûteux que le texte).
        /// </summary>
        [HttpPost("{conversationId:int}/images")]
        [RateLimit(15, 1)]
        public async Task<IActionResult> SendImage(int conversationId, [FromForm] IFormFile file)
        {
            int actorId = User.GetUserId();
            string? actorRole = Roles.RoleOf(User);

            ServiceResult<MessageDto> result =
                await _messaging.SendImageMessage(actorId, actorRole, conversationId, file);

            if (!result.Success)
            {
                if (result.ErrorKind == ServiceErrorKind.RateLimited)
                    return StatusCode(StatusCodes.Status429TooManyRequests, result);

                return BadRequest(result);
            }

            return Ok(result.Data);
        }

        /// <summary>
        /// Sert une photo de message (schéma par utilisateur, feature 40) rangée sous le dossier de
        /// son expéditeur (<c>uploads/users/{ownerId}/messages/{conversationId}</c>), UNIQUEMENT à un
        /// membre de la conversation. Hors arborescence statique : seul point d'accès, non énumérable
        /// (GUID) et gaté par appartenance. 404 si non-membre, fichier absent ou nom invalide.
        /// </summary>
        [HttpGet("media/{ownerId:int}/{conversationId:int}/{fileName}")]
        [RateLimit(240, 1)]
        public async Task<IActionResult> GetMedia(int ownerId, int conversationId, string fileName)
        {
            int actorId = User.GetUserId();
            MessageMediaFile? media = await _messaging.ResolveMediaAsync(actorId, ownerId, conversationId, fileName);
            if (media == null)
                return NotFound();

            return PhysicalFile(media.PhysicalPath, media.ContentType);
        }

        /// <summary>
        /// Endpoint média HÉRITÉ (pré-migration feature 40) : sert une photo sous
        /// <c>uploads/messages/{conversationId}</c>. Conservé pour les médias non encore migrés
        /// pendant la bascule. Mêmes garde-fous d'appartenance/anti-traversal.
        /// </summary>
        [HttpGet("media/{conversationId:int}/{fileName}")]
        [RateLimit(240, 1)]
        public async Task<IActionResult> GetMediaLegacy(int conversationId, string fileName)
        {
            int actorId = User.GetUserId();
            MessageMediaFile? media = await _messaging.ResolveMediaAsync(actorId, conversationId, fileName);
            if (media == null)
                return NotFound();

            return PhysicalFile(media.PhysicalPath, media.ContentType);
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

        [HttpPost("{id:int}/report")]
        [RateLimit(5, 1)]
        public async Task<IActionResult> Report(int id, [FromBody] ReportRequest req)
        {
            ServiceResult result = await _reportService.ReportMessage(
                User.GetUserId(), Roles.RoleOf(User), id, req.Reason);
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
