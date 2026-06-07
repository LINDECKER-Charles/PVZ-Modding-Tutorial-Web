using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Worker;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    public class SecurityController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IBackgroundTaskQueue _backgroundTaskQueue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAuditLogger _auditLogger;
        private readonly IRefreshService _refreshService;


        public SecurityController(AppDbContext context, IConfiguration config, IBackgroundTaskQueue backgroundTaskQueue, IServiceScopeFactory scopeFactory, IAuditLogger auditLogger, IRefreshService refreshService)
        {
            _context = context;
            _config = config;
            _backgroundTaskQueue = backgroundTaskQueue;
            _scopeFactory = scopeFactory;
            _auditLogger = auditLogger;
            _refreshService = refreshService;
        }

        [RateLimit(3, 60)]
        [HttpPost("send-reset-password")]
        public async Task<IActionResult> ResendPassword([FromQuery] string email)
        {
            // Réponse constante : le statut d'existence d'un compte ne doit pas fuiter
            // via ce endpoint. Si l'utilisateur n'existe pas, on renvoie quand même 200
            // sans rien faire en arrière-plan.
            string genericResponseMessage = "Si un compte existe pour cet email, un lien de réinitialisation lui a été envoyé.";

            string? normalized = EmailNormalizer.Normalize(email);
            User? user = normalized is null
                ? null
                : await _context.Users
                    .Include(u => u.ResetToken)
                    .FirstOrDefaultAsync(u => u.Email == normalized);

            if (user == null)
                return Ok(new { message = genericResponseMessage });

            int userId = user.Id;

            _backgroundTaskQueue.Enqueue(async token =>
            {
                using IServiceScope scope = _scopeFactory.CreateScope();

                AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                IMailSender mailSender = scope.ServiceProvider.GetRequiredService<IMailSender>();
                
                User? persistedUser = await db.Users
                    .Include(u => u.ResetToken)
                    .FirstOrDefaultAsync(u => u.Id == userId, token);
                
                if( persistedUser == null) return;
                    
                if (persistedUser.ResetToken != null)
                {
                    db.ResetTokens.Remove(persistedUser.ResetToken);
                }
                

                // Crée un reset-token : le plain token part dans l'email, seul le hash SHA-256 est stocké
                (string plainToken, ResetToken resetToken) = ResetTokenFactory.CreateResetToken(persistedUser);
                db.ResetTokens.Add(resetToken);
                await db.SaveChangesAsync();

                // Envoie l’email de vérification
                string baseUrl = _config["App:BaseUrl"]
                    ?? throw new Exception("App:BaseUrl manquant");
                string appName = _config["App:Name"]
                    ?? throw new Exception("App:Name manquant");

                EmailContent emailContent = EmailFormateur.FormateResetPasswordEmail(
                    appName,
                    baseUrl,
                    persistedUser,
                    plainToken
                );
                await _auditLogger.LogAsync("RESET_PASSWORD_EMAIL_SENT", user.Id, $"User: {user.Email} received reset password email");
                await mailSender.SendEmailAsync(persistedUser.Email, emailContent.Subject, emailContent.Body);   
            });
            
            
            return Ok(new { message = genericResponseMessage });
        }

        [RateLimit(5, 1)]
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Token))
                return BadRequest(new { message = "Token invalide ou expiré." });

            PasswordPolicyResult policy = PasswordPolicy.Validate(request.NewPassword);
            if (!policy.IsValid)
                return BadRequest(new { message = policy.Error });

            string tokenHash = TokenHasher.Hash(request.Token);

            ResetToken? resetToken = await _context.ResetTokens
                .Include(rt => rt.User)
                    .ThenInclude(u => u.RefreshToken)
                .FirstOrDefaultAsync(rt => rt.Token == tokenHash);

            if (resetToken == null || resetToken.IsExpired())
            {
                return BadRequest(new { message = "Token invalide ou expiré." });
            }

            User user = resetToken.User;
            user.Password = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            _context.ResetTokens.Remove(resetToken);

            // Invalide toute session active (refresh token existant) : un attaquant qui a
            // compromis un refresh token conserverait l'accès 7 jours après le reset sinon.
            await _refreshService.InvalidateRefreshTokenAsync(user);

            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("RESET_PASSWORD_COMPLETED", user.Id, $"User: {user.Email} reset their password");
            return Ok(new { message = "Mot de passe réinitialisé avec succès." });
        }

        // Réservé à l'utilisateur authentifié (page "changer d'email").
        // Exposer cet endpoint en anonyme revient à offrir un oracle
        // d'énumération de comptes.
        [Authorize]
        [RateLimit(20, 60)]
        [HttpPost("email-availability")]
        public async Task<IActionResult> CheckEmailAvailability([FromQuery] string email)
        {
            string? normalized = EmailNormalizer.Normalize(email);
            if (normalized is null) return Ok(false);
            bool emailExists = await _context.Users.AnyAsync(u => u.Email == normalized);
            return Ok(emailExists);
        }
    }

}
