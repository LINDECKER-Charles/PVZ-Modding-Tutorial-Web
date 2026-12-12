using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(200, 1)]
    [ApiController]
    [Route("api/[controller]")]
    public class AdminController : ControllerBase
    {
        private readonly IUserRepository _userRepository;
        private readonly IAdminUserService _adminUserService;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditLogger _auditLogger;
        private readonly IAdminContentService _adminContentService;
        private readonly IAdminModerationService _adminModerationService;
        private readonly IAccountSessionRevoker _sessionRevoker;

        public AdminController(
            IUserRepository userRepository,
            IAdminUserService adminUserService,
            IWebHostEnvironment env,
            IAuditLogger auditLogger,
            IAdminContentService adminContentService,
            IAdminModerationService adminModerationService,
            IAccountSessionRevoker sessionRevoker)
        {
            _userRepository = userRepository;
            _adminUserService = adminUserService;
            _env = env;
            _auditLogger = auditLogger;
            _adminContentService = adminContentService;
            _adminModerationService = adminModerationService;
            _sessionRevoker = sessionRevoker;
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
            User? user = await _adminUserService.FindTrackedByNormalizedEmailAsync(normalized);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            bool credentialsChange = !string.IsNullOrEmpty(request.Password)
                || (!string.IsNullOrWhiteSpace(request.Email) && EmailNormalizer.Normalize(request.Email) != user.Email);

            if (IsSelf(user))
            {
                // Ses propres identifiants passent par le profil, qui exige le mot de passe actuel :
                // une session d'administrateur volée ne suffit pas à s'emparer du compte.
                if (credentialsChange)
                    return BadRequest(new { message = "Modifiez vos propres e-mail et mot de passe depuis votre profil." });
            }
            else if (!Roles.CanActOn(CurrentRole(), user.Role))
            {
                return Forbid();
            }

            user.UpdateProfileAdmin(request);
            await _adminUserService.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "ADMIN_USER_UPDATED",
                CurrentUserId(),
                $"Profil de {user.Email} modifié (nom: {Changed(request.Username)}, e-mail: {Changed(request.Email)}, mot de passe: {Changed(request.Password)}).");

            // Identifiants imposés par un administrateur : toute session et tout jeton MCP
            // antérieurs du compte tombent.
            if (credentialsChange)
                await _sessionRevoker.RevokeAllAsync(user.Id, CurrentUserId(), "identifiants modifiés par un administrateur");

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
            User? user = await _adminUserService.FindTrackedByNormalizedEmailAsync(normalized);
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
            await _adminUserService.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "ADMIN_ROLE_CHANGED",
                CurrentUserId(),
                $"Role of {user.Email} changed from {previousRole} to {user.Role}");

            // Rétrogradation ou bannissement : sessions et jetons MCP révoqués. Promotion :
            // le nouveau rôle s'applique dès la requête suivante.
            if (Roles.Rank(user.Role) < Roles.Rank(previousRole))
                await _sessionRevoker.RevokeAllAsync(user.Id, CurrentUserId(), $"rôle {previousRole} -> {user.Role}");
            else
                _sessionRevoker.RefreshAccountState(user.Id);

            return Ok(new { message = "Rôle mis à jour.", role = user.Role });
        }

        [HttpGet("pdp/{userEmail}")]
        public async Task<IActionResult> GetUserPdp(string userEmail)
        {
            string normalized = EmailNormalizer.Normalize(userEmail) ?? string.Empty;
            User? user = await _adminUserService.FindTrackedByNormalizedEmailAsync(normalized);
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
            User? user = await _adminUserService.FindTrackedByNormalizedEmailAsync(normalized);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            if (!IsSelf(user) && !Roles.CanActOn(CurrentRole(), user.Role))
                return Forbid();

            await _adminUserService.DeleteAsync(user);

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
            if (!await _adminUserService.ExistsAsync(userId))
                return NotFound(new { message = "Utilisateur introuvable" });

            PagedResult<AdminUserContentItem> result =
                await _adminContentService.GetUserContent(userId, page, pageSize);

            return Ok(result);
        }

        // --- Modération RGPD : données sensibles d'un utilisateur (feature 20) ---
        // Lecture seule, réservée MODDER+, tracée systématiquement (accès données privées).
        // CanActOn empêche un MODDER d'inspecter un ADMIN/SUPER_ADMIN (rang égal/supérieur).

        // Messages privés ENVOYÉS par l'utilisateur, paginés, avec contexte de conversation.
        [Authorize(Roles = Roles.ModerationPolicy)]
        [HttpGet("users/{userId:int}/messages")]
        public async Task<IActionResult> GetUserMessages(
            int userId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            IActionResult? guard = await GuardInspectAsync(userId);
            if (guard != null)
                return guard;

            PagedResult<AdminUserMessageItem> result =
                await _adminModerationService.GetUserMessages(userId, page, pageSize);

            await _auditLogger.LogAsync(
                "ADMIN_USER_MESSAGES_VIEWED", CurrentUserId(),
                $"Private messages of user #{userId} viewed (page {page}).");

            return Ok(result);
        }

        // Agrégation de TOUTES les images uploadées par l'utilisateur (forum, tuto, MP, avatar).
        [Authorize(Roles = Roles.ModerationPolicy)]
        [HttpGet("users/{userId:int}/media")]
        public async Task<IActionResult> GetUserMedia(
            int userId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            IActionResult? guard = await GuardInspectAsync(userId);
            if (guard != null)
                return guard;

            PagedResult<AdminUserMediaItem> result =
                await _adminModerationService.GetUserMedia(ContentViewer.From(User), userId, page, pageSize);

            await _auditLogger.LogAsync(
                "ADMIN_USER_MEDIA_VIEWED", CurrentUserId(),
                $"Uploaded media of user #{userId} viewed (page {page}).");

            return Ok(result);
        }

        // Aperçu authentifié d'un média listé par GetUserMedia/GetConversationMessages : la
        // diffusion statique n'est pas garantie en production et l'endpoint média de messagerie
        // est réservé aux MEMBRES de la conversation. La consultation de la liste est déjà
        // auditée (ADMIN_USER_MEDIA_VIEWED / ADMIN_CONVERSATION_MESSAGES_VIEWED) ; on n'audite
        // pas chaque vignette pour ne pas noyer le journal (N fetches par page listée).
        [Authorize(Roles = Roles.ModerationPolicy)]
        [HttpGet("users/{userId:int}/media/file")]
        public async Task<IActionResult> GetUserMediaFile(int userId, [FromQuery] string? path = null)
        {
            IActionResult? guard = await GuardInspectAsync(userId);
            if (guard != null)
                return guard;

            AdminUserMediaFile? file = await _adminModerationService.ResolveUserMediaFileAsync(userId, path);
            if (file == null)
                return NotFound(new { message = "Média introuvable." });

            return PhysicalFile(file.PhysicalPath, file.ContentType);
        }

        // Conversations privées auxquelles l'utilisateur participe (liste cliquable), triées par
        // dernière activité. Consultation MP = donnée sensible -> MODERATEUR+, audité.
        [Authorize(Roles = Roles.ModerationPolicy)]
        [HttpGet("users/{userId:int}/conversations")]
        public async Task<IActionResult> GetUserConversations(
            int userId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            IActionResult? guard = await GuardInspectAsync(userId);
            if (guard != null)
                return guard;

            PagedResult<AdminUserConversationItem> result =
                await _adminModerationService.GetUserConversations(userId, page, pageSize);

            await _auditLogger.LogAsync(
                "ADMIN_USER_CONVERSATIONS_VIEWED", CurrentUserId(),
                $"Private conversations of user #{userId} viewed (page {page}).");

            return Ok(result);
        }

        // Fil COMPLET d'une conversation (envoyés ET reçus). 404 si l'utilisateur inspecté n'est
        // pas participant de la conversation (cohérent avec l'absence de fuite d'info).
        [Authorize(Roles = Roles.ModerationPolicy)]
        [HttpGet("users/{userId:int}/conversations/{conversationId:int}/messages")]
        public async Task<IActionResult> GetConversationMessages(
            int userId,
            int conversationId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            IActionResult? guard = await GuardInspectAsync(userId);
            if (guard != null)
                return guard;

            PagedResult<AdminConversationMessageItem>? result =
                await _adminModerationService.GetConversationMessages(userId, conversationId, page, pageSize);
            if (result == null)
                return NotFound(new { message = "Conversation introuvable." });

            await _auditLogger.LogAsync(
                "ADMIN_CONVERSATION_MESSAGES_VIEWED", CurrentUserId(),
                $"Conversation #{conversationId} of user #{userId} viewed (page {page}).");

            return Ok(result);
        }

        // Garde d'inspection partagée : 404 si la cible n'existe pas, 403 si l'acteur ne la
        // surclasse pas (CanActOn). Retourne null quand l'accès est autorisé.
        private async Task<IActionResult?> GuardInspectAsync(int userId)
        {
            string? targetRole = await _adminUserService.GetRoleAsync(userId);
            if (targetRole == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            int? actorId = CurrentUserId();
            // Auto-inspection autorisée ; sinon l'acteur doit strictement surclasser la cible.
            if (!(actorId.HasValue && actorId.Value == userId)
                && !Roles.CanActOn(CurrentRole(), targetRole))
                return Forbid();

            return null;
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

        private int? CurrentUserId() => User.GetUserIdOrNull();

        private static string Changed(string? value) => string.IsNullOrEmpty(value) ? "inchangé" : "modifié";

        private bool IsSelf(User target)
        {
            int? id = CurrentUserId();
            return id.HasValue && id.Value == target.Id;
        }
    }
}
