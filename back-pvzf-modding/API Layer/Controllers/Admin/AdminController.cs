using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(200, 1)]
    [ApiController]
    [Route("api/[controller]")]
    public class AdminController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IUserRepository _userRepository;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditLogger _auditLogger;
        private readonly IAdminContentService _adminContentService;

        public AdminController(
            AppDbContext context,
            IUserRepository userRepository,
            IWebHostEnvironment env,
            IAuditLogger auditLogger,
            IAdminContentService adminContentService)
        {
            _context = context;
            _userRepository = userRepository;
            _env = env;
            _auditLogger = auditLogger;
            _adminContentService = adminContentService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] int limit = 20,
            [FromQuery] int offset = 0,
            [FromQuery] string? search = null,
            [FromQuery] string? role = null,
            [FromQuery] bool? verified = null)
        {
            if (!string.IsNullOrWhiteSpace(role) && !Roles.IsValid(role!.ToUpper()))
                return BadRequest(new { message = "Rôle invalide." });

            PagedResult<UsersInfo> page = await _userRepository.GetAllForAdminAsync(
                new AdminUsersQuery(limit, offset, search, role, verified));

            return Ok(page);
        }

        [HttpGet("{userEmail}")]
        public async Task<IActionResult> GetUser(string userEmail)
        {
            UsersInfo? user = await _userRepository.GetByEmailForAdminAsync(userEmail);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            return Ok(user);
        }

        [HttpPatch("{userEmail}")]
        public async Task<IActionResult> PatchUser([FromBody] UpdateUserAdminRequest request, string userEmail)
        {
            if (!string.IsNullOrEmpty(request.Password))
            {
                PasswordPolicyResult policy = PasswordPolicy.Validate(request.Password);
                if (!policy.IsValid)
                    return BadRequest(new { message = policy.Error });
            }

            string normalized = EmailNormalizer.Normalize(userEmail) ?? string.Empty;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalized);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            if (!IsSelf(user) && !Roles.CanActOn(CurrentRole(), user.Role))
                return Forbid();

            user.UpdateProfileAdmin(request);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Profil mis à jour avec succès." });
        }

        // Assoupli depuis SuperAdmin -> AdminPolicy pour permettre à un ADMIN
        // d'attribuer/retirer MODDER (cf. docs/tutorial-system.md §2.1). L'escalade
        // est verrouillée par les gardes de rang ci-dessous.
        [Authorize(Roles = Roles.AdminPolicy)]
        [HttpPatch("{userEmail}/role")]
        public async Task<IActionResult> PatchUserRole([FromBody] UpdateUserRoleRequest request, string userEmail)
        {
            if (!Roles.IsValid(request.Role))
                return BadRequest(new { message = "Rôle invalide." });

            // A SUPER_ADMIN cannot be created or removed through the API. That
            // role is only provisioned out-of-band (seed / DB) to prevent
            // lateral escalation between super-admins.
            if (request.Role == Roles.SuperAdmin)
                return BadRequest(new { message = "Le rôle SUPER_ADMIN ne peut être assigné via l'API." });

            string normalized = EmailNormalizer.Normalize(userEmail) ?? string.Empty;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalized);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            if (user.Role == Roles.SuperAdmin)
                return Forbid();

            if (IsSelf(user))
                return BadRequest(new { message = "Impossible de modifier son propre rôle." });

            // Anti-escalade : on ne peut attribuer qu'un rôle strictement inférieur
            // à son propre rang, ni agir sur une cible qu'on ne surclasse pas.
            // Concrètement un ADMIN peut donner/retirer MODDER et USER, mais pas ADMIN.
            string? actorRole = CurrentRole();
            if (Roles.Rank(request.Role) >= Roles.Rank(actorRole))
                return Forbid();
            if (!Roles.CanActOn(actorRole, user.Role))
                return Forbid();

            string previousRole = user.Role;
            user.Role = request.Role;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "ADMIN_ROLE_CHANGED",
                CurrentUserId(),
                $"Role of {user.Email} changed from {previousRole} to {user.Role}");

            return Ok(new { message = "Rôle mis à jour.", role = user.Role });
        }

        [HttpGet("pdp/{userEmail}")]
        public async Task<IActionResult> GetUserPdp(string userEmail)
        {
            string normalized = EmailNormalizer.Normalize(userEmail) ?? string.Empty;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalized);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            if (string.IsNullOrEmpty(user.PdpPath))
                return NotFound();

            string filePath = Path.Combine(_env.WebRootPath, user.PdpPath);
            if (!System.IO.File.Exists(filePath))
                return NotFound();

            var provider = new FileExtensionContentTypeProvider();
            if (!provider.TryGetContentType(filePath, out string? contentType))
                contentType = "application/octet-stream";

            return PhysicalFile(filePath, contentType);
        }

        [HttpDelete("{userEmail}")]
        public async Task<IActionResult> DeleteUser(string userEmail)
        {
            string normalized = EmailNormalizer.Normalize(userEmail) ?? string.Empty;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalized);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            if (!IsSelf(user) && !Roles.CanActOn(CurrentRole(), user.Role))
                return Forbid();

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "ADMIN_USER_DELETED",
                CurrentUserId(),
                $"User {user.Email} (role={user.Role}) deleted by admin");

            return Ok(new { message = "Compte utilisateur supprimé avec succès." });
        }

        // --- Modération du contenu ---

        // Flux chronologique fusionné (topics + commentaires) d'un utilisateur, vue modération.
        [HttpGet("users/{userId:int}/content")]
        public async Task<IActionResult> GetUserContent(
            int userId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (!await _context.Users.AnyAsync(u => u.Id == userId))
                return NotFound(new { message = "Utilisateur introuvable" });

            PagedResult<AdminUserContentItem> result =
                await _adminContentService.GetUserContent(userId, page, pageSize);

            return Ok(result);
        }

        // Soft-delete d'un topic ou d'un commentaire (type ∈ {topic, comment}).
        [HttpDelete("content/{type}/{id:int}")]
        public async Task<IActionResult> SoftDeleteContent(string type, int id)
        {
            if (!Enum.TryParse(type, ignoreCase: true, out AdminContentType contentType))
                return BadRequest(new { message = "Type de contenu invalide." });

            bool ok = await _adminContentService.SoftDelete(contentType, id);
            if (!ok)
                return NotFound(new { message = "Contenu introuvable." });

            string action = contentType == AdminContentType.Topic
                ? "ADMIN_TOPIC_SOFT_DELETED"
                : "ADMIN_COMMENT_SOFT_DELETED";
            await _auditLogger.LogAsync(action, CurrentUserId(),
                $"{contentType} #{id} soft-deleted by admin.");

            return Ok(new { message = "Contenu masqué." });
        }

        // File de modération : brouillons à relire + brouillons d'équipe (mini-cours + topics).
        [HttpGet("moderation")]
        [RateLimit(60, 1)]
        public async Task<IActionResult> Moderation()
        {
            int actorId = CurrentUserId() ?? 0;
            var dashboard = await _adminContentService.GetModerationDashboard(actorId);
            return Ok(dashboard);
        }

        private string? CurrentRole() => Roles.RoleOf(User);

        private int? CurrentUserId()
        {
            string? raw = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(raw, out int id) ? id : null;
        }

        private bool IsSelf(User target)
        {
            int? id = CurrentUserId();
            return id.HasValue && id.Value == target.Id;
        }
    }
}
