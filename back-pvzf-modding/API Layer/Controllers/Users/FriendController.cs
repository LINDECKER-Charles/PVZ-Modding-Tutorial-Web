using System.Security.Claims;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Friends;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [RateLimit(60, 1)]
    public class FriendController : ControllerBase
    {
        private readonly IFriendRequestService _friendRequestService;
        private readonly AppDbContext _context;

        public FriendController(
            IFriendRequestService friendRequestService,
            AppDbContext context)
        {
            _friendRequestService = friendRequestService;
            _context = context;
        }

        [HttpPost("request")]
        public async Task<IActionResult> SendRequest([FromBody] SlugDto dto)
        {
            int currentUserId = GetCurrentUserId();

            User? targetUser = await GetUserBySlug(dto.Slug);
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
            int currentUserId = GetCurrentUserId();

            User? senderUser = await GetUserBySlug(dto.Slug);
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
            int currentUserId = GetCurrentUserId();

            User? senderUser = await GetUserBySlug(dto.Slug);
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
            int currentUserId = GetCurrentUserId();

            User? targetUser = await GetUserBySlug(dto.Slug);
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
            int currentUserId = GetCurrentUserId();
            var friends = await _friendRequestService.GetFriends(currentUserId);
            return Ok(friends);
        }

        [HttpGet("requests/received")]
        public async Task<IActionResult> GetReceivedRequests()
        {
            int currentUserId = GetCurrentUserId();
            var requests = await _friendRequestService.GetReceivedRequests(currentUserId);
            return Ok(requests);
        }

        [HttpGet("requests/sent")]
        public async Task<IActionResult> GetSentRequests()
        {
            int currentUserId = GetCurrentUserId();
            var requests = await _friendRequestService.GetSentRequests(currentUserId);
            return Ok(requests);
        }

        [HttpDelete("friend")]
        public async Task<IActionResult> RemoveFriend([FromBody] SlugDto dto)
        {
            int currentUserId = GetCurrentUserId();

            User? targetUser = await GetUserBySlug(dto.Slug);
            if (targetUser == null)
                return NotFound("Utilisateur introuvable.");

            var result = await _friendRequestService.RemoveFriend(currentUserId, targetUser.Id);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        private async Task<User?> GetUserBySlug(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            string normalized = slug.Trim().ToLowerInvariant();

            return await _context.Users
                .FirstOrDefaultAsync(u => u.Slug == normalized);
        }

        private int GetCurrentUserId()
        {
            string? userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                throw new UnauthorizedAccessException("Utilisateur non authentifié.");

            return int.Parse(userId);
        }
    }

    public class SlugDto
    {
        public required string Slug { get; set; }
    }
}
