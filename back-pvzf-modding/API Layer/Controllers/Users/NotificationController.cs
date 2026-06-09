using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/notifications")]
    [Authorize]
    public class NotificationController : ControllerBase
    {
        private readonly INotificationService _notificationService;

        public NotificationController(INotificationService notificationService)
        {
            _notificationService = notificationService;
        }

        [HttpGet]
        [RateLimit(120, 1)]
        public async Task<IActionResult> List([FromQuery] int limit = 20, [FromQuery] int offset = 0)
        {
            int userId = User.GetUserId();
            PagedResult<NotificationDto> page = await _notificationService.ListForUser(userId, limit, offset);
            return Ok(page);
        }

        [HttpGet("unread-count")]
        [RateLimit(120, 1)]
        public async Task<IActionResult> UnreadCount()
        {
            int userId = User.GetUserId();
            int count = await _notificationService.CountUnread(userId);
            return Ok(new { count });
        }

        [HttpPost("{id:int}/read")]
        [RateLimit(60, 1)]
        public async Task<IActionResult> MarkRead(int id)
        {
            int userId = User.GetUserId();
            bool found = await _notificationService.MarkRead(userId, id);
            if (!found)
                return NotFound(ServiceResult.Fail("Notification introuvable."));

            return Ok(ServiceResult.Ok("Notification marquée comme lue."));
        }

        [HttpPost("read-all")]
        [RateLimit(30, 1)]
        public async Task<IActionResult> MarkAllRead()
        {
            int userId = User.GetUserId();
            await _notificationService.MarkAllRead(userId);
            return Ok(ServiceResult.Ok("Notifications marquées comme lues."));
        }

        // DELETE sur la collection racine : sémantique REST de suppression de l'ensemble
        // des notifications de l'appelant (cohérent avec le GET racine qui liste la collection).
        [HttpDelete]
        [RateLimit(30, 1)]
        public async Task<IActionResult> ClearAll()
        {
            int userId = User.GetUserId();
            await _notificationService.ClearAllAsync(userId);
            return Ok(ServiceResult.Ok("Notifications supprimées."));
        }
    }
}
