using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Worker;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Users
{
    public sealed class SecurityService : ISecurityService
    {
        private const string InvalidOrExpiredTokenMessage = "Token invalide ou expiré.";

        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IBackgroundTaskQueue _backgroundTaskQueue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAuditLogger _auditLogger;
        private readonly IAccountSessionRevoker _sessionRevoker;

        public SecurityService(
            AppDbContext context,
            IConfiguration config,
            IBackgroundTaskQueue backgroundTaskQueue,
            IServiceScopeFactory scopeFactory,
            IAuditLogger auditLogger,
            IAccountSessionRevoker sessionRevoker)
        {
            _context = context;
            _config = config;
            _backgroundTaskQueue = backgroundTaskQueue;
            _scopeFactory = scopeFactory;
            _auditLogger = auditLogger;
            _sessionRevoker = sessionRevoker;
        }

        public async Task RequestPasswordResetAsync(string? email, CancellationToken ct = default)
        {
            string? normalized = EmailNormalizer.Normalize(email);
            if (normalized is null)
                return;

            // Lecture sans suivi : on n'a besoin que de l'existence et de l'Id pour
            // requalifier l'utilisateur dans le scope de la tâche de fond.
            User? user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email == normalized, ct);

            if (user == null)
                return;

            int userId = user.Id;

            _backgroundTaskQueue.Enqueue(async token =>
            {
                using IServiceScope scope = _scopeFactory.CreateScope();

                AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                IMailSender mailSender = scope.ServiceProvider.GetRequiredService<IMailSender>();

                User? persistedUser = await db.Users
                    .Include(u => u.ResetToken)
                    .FirstOrDefaultAsync(u => u.Id == userId, token);

                if (persistedUser == null) return;

                if (persistedUser.ResetToken != null)
                    db.ResetTokens.Remove(persistedUser.ResetToken);

                // Crée un reset-token : le plain token part dans l'email, seul le hash SHA-256 est stocké
                (string plainToken, ResetToken resetToken) = ResetTokenFactory.CreateResetToken(persistedUser);
                db.ResetTokens.Add(resetToken);
                await db.SaveChangesAsync(token);

                string baseUrl = _config["App:BaseUrl"]
                    ?? throw new Exception("App:BaseUrl manquant");
                string appName = _config["App:Name"]
                    ?? throw new Exception("App:Name manquant");

                EmailContent emailContent = EmailFormateur.FormateResetPasswordEmail(
                    appName,
                    baseUrl,
                    persistedUser,
                    plainToken,
                    persistedUser.PreferredLanguage);

                await _auditLogger.LogAsync("RESET_PASSWORD_EMAIL_SENT", persistedUser.Id, $"User: {persistedUser.Email} received reset password email");
                await mailSender.SendEmailAsync(
                    new OutgoingEmail(persistedUser.Email, emailContent.Subject, emailContent.Body), token);
            });
        }

        public async Task<PasswordResetResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(request.Token))
                return PasswordResetResult.Fail(InvalidOrExpiredTokenMessage);

            // La complexité (majuscule/minuscule/chiffre/spécial) n'est pas exprimable en
            // DataAnnotation : on conserve PasswordPolicy au-delà du simple contrôle de longueur.
            PasswordPolicyResult policy = PasswordPolicy.Validate(request.NewPassword);
            if (!policy.IsValid)
                return PasswordResetResult.Fail(policy.Error!);

            string tokenHash = TokenHasher.Hash(request.Token);

            ResetToken? resetToken = await _context.ResetTokens
                .Include(rt => rt.User)
                    .ThenInclude(u => u.RefreshToken)
                .FirstOrDefaultAsync(rt => rt.Token == tokenHash, ct);

            if (resetToken == null || resetToken.IsExpired())
                return PasswordResetResult.Fail(InvalidOrExpiredTokenMessage);

            User user = resetToken.User;
            user.Password = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            _context.ResetTokens.Remove(resetToken);

            await _context.SaveChangesAsync(ct);

            // Coupe tout accès antérieur (sessions et jetons MCP) : un attaquant qui détient une
            // session ou un jeton le conserverait sinon après la réinitialisation.
            await _sessionRevoker.RevokeAllAsync(user.Id, user.Id, "réinitialisation du mot de passe", ct);

            await _auditLogger.LogAsync("RESET_PASSWORD_COMPLETED", user.Id, $"User: {user.Email} reset their password");
            return PasswordResetResult.Ok("Mot de passe réinitialisé avec succès.");
        }

        public async Task<bool> IsEmailTakenAsync(string? email, CancellationToken ct = default)
        {
            string? normalized = EmailNormalizer.Normalize(email);
            if (normalized is null)
                return false;

            return await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.Email == normalized, ct);
        }
    }
}
