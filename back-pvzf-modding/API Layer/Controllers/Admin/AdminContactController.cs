using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Support;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Infrastructure.Services.Application.Support;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    /// <summary>
    /// Demandes du formulaire de contact, vue back-office (ADMIN+).
    /// Liste paginée filtrable (type/statut) + changement de statut (traité / nouveau).
    /// Cf. feature 21.
    /// </summary>
    [ApiController]
    [Route("api/admin/contact")]
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(60, 1)]
    public class AdminContactController : ControllerBase
    {
        private readonly IContactService _contactService;

        public AdminContactController(IContactService contactService)
        {
            _contactService = contactService;
        }

        [HttpGet]
        public async Task<IActionResult> List(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] ContactRequestType? type = null,
            [FromQuery] ContactRequestStatus? status = null)
        {
            PagedResult<ContactRequestItem> requests =
                await _contactService.GetRequestsAsync(page, pageSize, type, status);
            return Ok(requests);
        }

        [HttpPost("{id:int}/status")]
        public async Task<IActionResult> SetStatus(int id, [FromBody] UpdateContactStatusRequest? req)
        {
            if (req?.Status is null)
                return BadRequest(ServiceResult.Fail("Statut invalide."));

            ServiceResult result = await _contactService.SetStatusAsync(User.GetUserId(), id, req.Status.Value);
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
