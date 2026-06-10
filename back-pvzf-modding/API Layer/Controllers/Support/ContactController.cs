using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Support;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Support;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Support
{
    /// <summary>
    /// Formulaire de contact public (footer) : signalement de problème ou feedback.
    /// Anti-spam : RateLimit strict par IP/utilisateur + honeypot géré côté service
    /// (rejet silencieux). La demande est toujours persistée avant la notification
    /// email aux admins (best-effort). Cf. feature 21.
    /// </summary>
    [ApiController]
    [Route("api/contact")]
    [AllowAnonymous]
    public class ContactController : ControllerBase
    {
        private readonly IContactService _contactService;

        public ContactController(IContactService contactService)
        {
            _contactService = contactService;
        }

        [HttpPost]
        [RateLimit(5, 60)]
        public async Task<IActionResult> Submit([FromBody] CreateContactRequest request)
        {
            ServiceResult result = await _contactService.SubmitAsync(request, User.GetUserIdOrNull());
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
