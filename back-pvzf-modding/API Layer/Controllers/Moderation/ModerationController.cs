using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Moderation;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Moderation;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Moderation
{
    /// <summary>
    /// Regroupe toutes les actions de modération MODDER+ : masquage de contenu et gel de
    /// compte. La hiérarchie (CanActOn) et l'audit sont appliqués dans le service. Cf. feature 05.
    /// </summary>
    [ApiController]
    [Route("api/moderation")]
    [Authorize(Roles = Roles.ModerationPolicy)]
    [RateLimit(60, 1)]
    public class ModerationController : ControllerBase
    {
        private readonly IModerationService _moderationService;

        public ModerationController(IModerationService moderationService)
        {
            _moderationService = moderationService;
        }

        // ----------------------------- Gel de compte -----------------------------

        [HttpPost("users/{userId:int}/freeze")]
        public async Task<IActionResult> FreezeUser(int userId, [FromBody] ModerationReasonRequest req)
        {
            ServiceResult result = await _moderationService.FreezeUser(
                User.GetUserId(), Roles.RoleOf(User), userId, req.Reason);
            return Map(result);
        }

        [HttpPost("users/{userId:int}/unfreeze")]
        public async Task<IActionResult> UnfreezeUser(int userId)
        {
            ServiceResult result = await _moderationService.UnfreezeUser(
                User.GetUserId(), Roles.RoleOf(User), userId);
            return Map(result);
        }

        // ----------------------------- Topics -----------------------------

        [HttpPost("topics/{id:int}/hide")]
        public async Task<IActionResult> HideTopic(int id, [FromBody] ModerationReasonRequest req)
        {
            ServiceResult result = await _moderationService.HideTopic(
                User.GetUserId(), Roles.RoleOf(User), id, req.Reason);
            return Map(result);
        }

        [HttpPost("topics/{id:int}/unhide")]
        public async Task<IActionResult> UnhideTopic(int id)
        {
            ServiceResult result = await _moderationService.UnhideTopic(
                User.GetUserId(), Roles.RoleOf(User), id);
            return Map(result);
        }

        // ----------------------------- Comments -----------------------------

        [HttpPost("comments/{id:int}/hide")]
        public async Task<IActionResult> HideComment(int id, [FromBody] ModerationReasonRequest req)
        {
            ServiceResult result = await _moderationService.HideComment(
                User.GetUserId(), Roles.RoleOf(User), id, req.Reason);
            return Map(result);
        }

        [HttpPost("comments/{id:int}/unhide")]
        public async Task<IActionResult> UnhideComment(int id)
        {
            ServiceResult result = await _moderationService.UnhideComment(
                User.GetUserId(), Roles.RoleOf(User), id);
            return Map(result);
        }

        /// <summary>
        /// Mappe le ServiceResult vers un statut cohérent : 404 (introuvable), 403 (hiérarchie),
        /// 400 (validation), 200 (succès). Le corps reste le ServiceResult (contrat front uniforme).
        /// </summary>
        private IActionResult Map(ServiceResult result)
        {
            if (result.Success)
                return Ok(result);

            return result.Message switch
            {
                ModerationService.NotFoundMessage => NotFound(result),
                ModerationService.ForbiddenMessage => StatusCode(StatusCodes.Status403Forbidden, result),
                _ => BadRequest(result)
            };
        }
    }
}
