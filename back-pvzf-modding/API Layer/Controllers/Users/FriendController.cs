using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Friends;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [RateLimit(60, 1)]
    public class FriendController : ControllerBase
    {
        private readonly IFriendRequestService _friendRequestService;
        private readonly IUserRepository _userRepository;

        public FriendController(
            IFriendRequestService friendRequestService,
            IUserRepository userRepository)
        {
            _friendRequestService = friendRequestService;
            _userRepository = userRepository;
        }

        [HttpPost("request")]
        public async Task<IActionResult> SendRequest([FromBody] SlugDto dto)
        {
            int currentUserId = User.GetUserId();

            User? targetUser = await _userRepository.FindBySlugAsync(dto.Slug);
            if (targetUser == null)
                return NotFound("Utilisateur introuvable.");

            var result = await _friendRequestService.SendRequest(currentUserId, targetUser.Id);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        [HttpPost("accept")]
        public async Task<IActionResult> AcceptRequest([FromBody] SlugDto dto)
        {
            int currentUserId = User.GetUserId();

            User? senderUser = await _userRepository.FindBySlugAsync(dto.Slug);
            if (senderUser == null)
                return NotFound("Utilisateur introuvable.");

            var result = await _friendRequestService.AcceptRequest(currentUserId, senderUser.Id);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        [HttpPost("reject")]
        public async Task<IActionResult> RejectRequest([FromBody] SlugDto dto)
        {
            int currentUserId = User.GetUserId();

            User? senderUser = await _userRepository.FindBySlugAsync(dto.Slug);
            if (senderUser == null)
                return NotFound("Utilisateur introuvable.");

            var result = await _friendRequestService.RejectRequest(currentUserId, senderUser.Id);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        [HttpDelete("request")]
        public async Task<IActionResult> CancelRequest([FromBody] SlugDto dto)
        {
            int currentUserId = User.GetUserId();

            User? targetUser = await _userRepository.FindBySlugAsync(dto.Slug);
            if (targetUser == null)
                return NotFound("Utilisateur introuvable.");

            var result = await _friendRequestService.CancelRequest(currentUserId, targetUser.Id);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        [HttpGet("list")]
        public async Task<IActionResult> GetFriends()
        {
            int currentUserId = User.GetUserId();
            var friends = await _friendRequestService.GetFriends(currentUserId);
            return Ok(friends);
        }

        [HttpGet("requests/received")]
        public async Task<IActionResult> GetReceivedRequests()
        {
            int currentUserId = User.GetUserId();
            var requests = await _friendRequestService.GetReceivedRequests(currentUserId);
            return Ok(requests);
        }

        [HttpGet("requests/sent")]
        public async Task<IActionResult> GetSentRequests()
        {
            int currentUserId = User.GetUserId();
            var requests = await _friendRequestService.GetSentRequests(currentUserId);
            return Ok(requests);
        }

        [HttpDelete("friend")]
        public async Task<IActionResult> RemoveFriend([FromBody] SlugDto dto)
        {
            int currentUserId = User.GetUserId();

            User? targetUser = await _userRepository.FindBySlugAsync(dto.Slug);
            if (targetUser == null)
                return NotFound("Utilisateur introuvable.");

            var result = await _friendRequestService.RemoveFriend(currentUserId, targetUser.Id);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }
    }

    public class SlugDto
    {
        public required string Slug { get; set; }
    }
}
