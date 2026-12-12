using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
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
    public sealed class UserAccountService : IUserAccountService
    {
        private static readonly TimeSpan SlugChangeCooldown = TimeSpan.FromHours(24);

        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IBackgroundTaskQueue _backgroundTaskQueue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAuditLogger _auditLogger;
        private readonly ISlugService _slugService;
        private readonly IAccountSessionRevoker _sessionRevoker;

        public UserAccountService(
            AppDbContext context,
            IConfiguration config,
            IBackgroundTaskQueue backgroundTaskQueue,
            IServiceScopeFactory scopeFactory,
            IAuditLogger auditLogger,
            ISlugService slugService,
            IAccountSessionRevoker sessionRevoker)
        {
            _context = context;
            _config = config;
            _backgroundTaskQueue = backgroundTaskQueue;
            _scopeFactory = scopeFactory;
            _auditLogger = auditLogger;
            _slugService = slugService;
            _sessionRevoker = sessionRevoker;
        }

        public Task<User?> GetBySlugAsync(string? slug, CancellationToken ct = default) =>
            _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Slug == slug, ct);

        public async Task<UpdateProfileResult> UpdateProfileAsync(string? slug, UpdateUserRequest request, CancellationToken ct = default)
        {
            // La complexité du mot de passe n'est pas exprimable en DataAnnotation (qui ne
            // couvre que la longueur) : on conserve PasswordPolicy au-delà du model binding.
            bool passwordChange = !string.IsNullOrEmpty(request.Password);
            if (passwordChange)
            {
                PasswordPolicyResult policy = PasswordPolicy.Validate(request.Password);
                if (!policy.IsValid)
                    return UpdateProfileResult.InvalidPassword(policy.Error!);
            }

            User? user = await _context.Users
                .Include(u => u.RefreshToken)
                .FirstOrDefaultAsync(u => u.Slug == slug, ct);
            if (user == null)
                return UpdateProfileResult.NotFound();

            // Identifiants (e-mail, mot de passe) : une session volée ne suffit pas à s'emparer
            // du compte, le mot de passe actuel est exigé.
            bool emailChange = !string.IsNullOrWhiteSpace(request.Email)
                && EmailNormalizer.Normalize(request.Email) != user.Email;
            if ((passwordChange || emailChange) && !CurrentPasswordMatches(user, request.CurrentPassword))
                return UpdateProfileResult.WrongCurrentPassword();

            try
            {
                user.UpdateProfile(request);
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return UpdateProfileResult.EmailConflict();
            }

            // Un changement de mot de passe coupe toutes les sessions et les jetons MCP : un
            // device volé ou un jeton fuité perd son accès (le device courant se reconnecte).
            if (passwordChange)
                await _sessionRevoker.RevokeAllAsync(user.Id, user.Id, "changement de mot de passe", ct);

            await _auditLogger.LogAsync("USER_PROFILE_UPDATED", user.Id, $"User: {user.Email} updated their profile");
            return UpdateProfileResult.Updated(passwordChange, user.Id, user.Email);
        }

        private static bool CurrentPasswordMatches(User user, string? currentPassword) =>
            !string.IsNullOrEmpty(currentPassword) && BCrypt.Net.BCrypt.Verify(currentPassword, user.Password);

        public async Task<bool> DeleteAsync(string? slug, CancellationToken ct = default)
        {
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug, ct);
            if (user == null)
                return false;

            _context.Users.Remove(user);
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync("USER_ACCOUNT_DELETED", user.Id, $"User: {user.Email} deleted their account");
            return true;
        }

        public async Task<UpdateSlugResult> UpdateSlugAsync(string? slug, UpdateSlugRequest request, CancellationToken ct = default)
        {
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug, ct);
            if (user == null)
                return UpdateSlugResult.NotFound();

            string requested = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();

            if (!_slugService.IsValidUserProvidedSlug(requested))
                return UpdateSlugResult.BadRequest("Slug invalide : 3-30 caractères, a-z, 0-9 ou tirets, sans tirets consécutifs ni en début/fin.");

            if (requested == user.Slug)
                return UpdateSlugResult.BadRequest("Ce slug est déjà le vôtre.");

            bool isAdmin = Roles.Rank(user.Role) >= Roles.Rank(Roles.Admin);

            if (!isAdmin && user.SlugChangedAt.HasValue)
            {
                DateTime nextAllowed = user.SlugChangedAt.Value.Add(SlugChangeCooldown);
                if (nextAllowed > DateTime.UtcNow)
                    return UpdateSlugResult.Cooldown($"Vous pourrez changer votre slug à nouveau le {nextAllowed:yyyy-MM-dd HH:mm} UTC.", nextAllowed);
            }

            if (await _slugService.IsSlugTakenAsync(requested, excludeUserId: user.Id, ct))
                return UpdateSlugResult.Conflict("Ce slug est déjà pris.");

            user.Slug = requested;
            user.SlugChangedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync("USER_SLUG_UPDATED", user.Id, $"User: {user.Email} updated slug to {requested}");
            return UpdateSlugResult.Ok(user.Slug);
        }

        public async Task<UpdateVisibilityResult> UpdateVisibilityAsync(string? slug, bool isPublic, CancellationToken ct = default)
        {
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug, ct);
            if (user == null)
                return UpdateVisibilityResult.NotFound();

            user.IsPublic = isPublic;
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync("USER_VISIBILITY_UPDATED", user.Id, $"User: {user.Email} set IsPublic={user.IsPublic}");
            return UpdateVisibilityResult.Updated(user.IsPublic);
        }

        public async Task<UpdateLanguageResult> UpdateLanguageAsync(string? slug, string? language, CancellationToken ct = default)
        {
            // On valide systématiquement contre la whitelist : ne jamais faire confiance
            // au code envoyé par le client (cf. spec i18n §7). Canonical normalise la casse.
            string? code = SupportedLanguages.Canonical(language?.Trim());
            if (code == null)
                return UpdateLanguageResult.NotSupported();

            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug, ct);
            if (user == null)
                return UpdateLanguageResult.NotFound();

            user.PreferredLanguage = code;
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync("USER_LANGUAGE_UPDATED", user.Id, $"User: {user.Email} -> {code}");
            return UpdateLanguageResult.Updated(code);
        }

        public async Task<PublicProfileResult> GetPublicProfileAsync(string slug, CancellationToken ct = default)
        {
            string normalized = (slug ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
                return PublicProfileResult.NotFound();

            User? user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Slug == normalized, ct);

            // Tri-état : on distingue slug inexistant (404) du compte privé (403). Pour un
            // profil privé on ne charge AUCUNE donnée sensible (ni username, ni avatar, ni
            // réputation) : seul l'état « privé » fuit, ce qui est le comportement demandé.
            if (user == null)
                return PublicProfileResult.NotFound();

            if (!user.IsPublic)
                return PublicProfileResult.Private();

            // Réputation = réactions reçues sur les topics et commentaires de l'utilisateur.
            // Deux comptes paramétrés (pas de N+1), agrégés côté base.
            int topicReactions = await _context.Reactions
                .CountAsync(r => r.Topic != null && r.Topic.AuthorId == user.Id, ct);
            int commentReactions = await _context.Reactions
                .CountAsync(r => r.Comment != null && r.Comment.AuthorId == user.Id, ct);

            return PublicProfileResult.Found(new PublicProfileResponse(
                user.Slug,
                user.Username,
                user.PdpPath,
                user.CreatedAt,
                user.SupporterSince,
                topicReactions + commentReactions,
                Roles.PublicRole(user.Role)));
        }

        public async Task<User?> GetPublicUserAsync(string slug, CancellationToken ct = default)
        {
            string normalized = (slug ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
                return null;

            return await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Slug == normalized && u.IsPublic, ct);
        }

        public async Task<bool> UpdatePdpPathAsync(string? slug, string filePath, CancellationToken ct = default)
        {
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug, ct);
            if (user == null)
                return false;

            user.PdpPath = filePath;
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync("USER_PDP_UPDATED", user.Id, $"User: {user.Email} updated their profile picture");
            return true;
        }

        public async Task<SendVerificationResult> SendVerificationEmailAsync(string? slug, CancellationToken ct = default)
        {
            User? user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Slug == slug, ct);

            if (user == null)
                return SendVerificationResult.NotFound();

            if (user.IsVerified)
                return SendVerificationResult.AlreadyVerified();

            int userId = user.Id;
            string userEmail = user.Email;

            _backgroundTaskQueue.Enqueue(async token =>
            {
                using IServiceScope scope = _scopeFactory.CreateScope();

                AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                IMailSender mailSender = scope.ServiceProvider.GetRequiredService<IMailSender>();

                User? persistedUser = await db.Users
                    .Include(u => u.VerificationToken)
                    .FirstOrDefaultAsync(u => u.Id == userId, token);

                if (persistedUser == null) return;

                if (persistedUser.VerificationToken != null)
                    db.VerificationTokens.Remove(persistedUser.VerificationToken);

                // Crée un verification-token : le plain token part dans l'email, seul le hash SHA-256 est stocké
                (string plainToken, VerificationToken verificationToken) = VerifyTokenFactory.CreateVerifyToken(persistedUser);
                db.VerificationTokens.Add(verificationToken);
                await db.SaveChangesAsync(token);

                string baseUrl = _config["App:BaseUrl"]
                    ?? throw new Exception("App:BaseUrl manquant");
                string appName = _config["App:Name"]
                    ?? throw new Exception("App:Name manquant");

                EmailContent emailContent = EmailFormateur.FormateVerificationEmail(
                    appName,
                    baseUrl,
                    persistedUser,
                    plainToken,
                    persistedUser.PreferredLanguage);

                await mailSender.SendEmailAsync(
                    new OutgoingEmail(persistedUser.Email, emailContent.Subject, emailContent.Body), token);
            });

            await _auditLogger.LogAsync("VERIFY_EMAIL_SENT", userId, $"User: {userEmail} received verification email");
            return SendVerificationResult.Queued();
        }

        public async Task<VerifyEmailResult> VerifyEmailAsync(string? token, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(token))
                return VerifyEmailResult.Invalid();

            string tokenHash = TokenHasher.Hash(token);

            VerificationToken? verifyToken = await _context.VerificationTokens
                .Include(vt => vt.User)
                .FirstOrDefaultAsync(vt => vt.Token == tokenHash, ct);

            if (verifyToken == null)
                return VerifyEmailResult.Invalid();

            if (verifyToken.IsExpired())
                return VerifyEmailResult.Expired();

            User user = verifyToken.User;
            if (user == null)
                return VerifyEmailResult.UserMissing();

            user.IsVerified = true;
            _context.VerificationTokens.Remove(verifyToken);
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync("USER_EMAIL_VERIFIED", user.Id, $"User: {user.Email} verified their email");
            return VerifyEmailResult.Ok();
        }
    }
}
