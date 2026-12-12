using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Users
{
    public sealed class AuthService : IAuthService
    {
        private const string BannedRole = "BANNED";
        private const string InvalidCredentialsMessage = "Identifiants invalides";
        private const string ExpiredSessionMessage = "Session expirée";
        private const string EmailTakenMessage = "Un compte avec cet email existe déjà.";

        private readonly AppDbContext _context;
        private readonly JwtService _jwtService;
        private readonly IRefreshService _refreshService;
        private readonly IAsyncAuditLogger _asyncAuditLogger;
        private readonly ISlugService _slugService;
        private readonly ILanguageResolver _languageResolver;

        public AuthService(
            AppDbContext context,
            JwtService jwtService,
            IRefreshService refreshService,
            IAsyncAuditLogger asyncAuditLogger,
            ISlugService slugService,
            ILanguageResolver languageResolver)
        {
            _context = context;
            _jwtService = jwtService;
            _refreshService = refreshService;
            _asyncAuditLogger = asyncAuditLogger;
            _slugService = slugService;
            _languageResolver = languageResolver;
        }

        /// <summary>Hash au coût par défaut, celui des mots de passe stockés.</summary>
        internal static readonly string TimingDummyHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N"));

        public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default)
        {
            string? email = EmailNormalizer.Normalize(request.Email);
            if (email is null)
                return AuthResult.Fail(InvalidCredentialsMessage);

            User? user = await _context.Users
                .Include(u => u.RefreshToken)
                .FirstOrDefaultAsync(u => u.Email == email, ct);

            // Un compte banni ou inexistant renvoie le même message, et coûte la même
            // vérification BCrypt (hash factice) : ni le contenu ni la durée de la réponse ne
            // permettent d'énumérer les comptes.
            bool passwordMatches = BCrypt.Net.BCrypt.Verify(request.Password, user?.Password ?? TimingDummyHash);
            if (user == null || user.Role == BannedRole || !passwordMatches)
                return AuthResult.Fail(InvalidCredentialsMessage);

            AuthTokens tokens = await IssueTokensAsync(user, newSession: true);
            _asyncAuditLogger.Log("LOGIN", user.Id, $"User: {user.Email} logged in");
            return AuthResult.Ok(tokens);
        }

        public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(refreshToken))
                return AuthResult.Fail(ExpiredSessionMessage);

            string tokenHash = TokenHasher.Hash(refreshToken);

            User? user = await _context.Users
                .Include(u => u.RefreshToken)
                .FirstOrDefaultAsync(u =>
                    u.RefreshToken != null &&
                    u.RefreshToken.Token == tokenHash, ct);

            // Message unifié : "inexistant / expiré / banni" leakaient chacun
            // une info différente côté client (enumeration, statut de ban).
            if (user == null
                || user.RefreshToken == null
                || user.Role == BannedRole
                || user.RefreshToken.ExpiresAt < DateTime.UtcNow
                || user.RefreshToken.SessionExpiresAt < DateTime.UtcNow)
                return AuthResult.Fail(ExpiredSessionMessage);

            AuthTokens tokens = await IssueTokensAsync(user, newSession: false);
            _asyncAuditLogger.Log("REFRESH", user.Id, $"User: {user.Email} refreshed token");
            return AuthResult.Ok(tokens);
        }

        public async Task LogoutAsync(string? refreshToken, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(refreshToken))
                return;

            string tokenHash = TokenHasher.Hash(refreshToken);

            User? user = await _context.Users
                .Include(u => u.RefreshToken)
                .FirstOrDefaultAsync(u =>
                    u.RefreshToken != null &&
                    u.RefreshToken.Token == tokenHash, ct);

            if (user == null)
                return;

            await _refreshService.InvalidateRefreshTokenAsync(user);
            _asyncAuditLogger.Log("LOGOUT", user.Id, $"User: {user.Email} logged out");
        }

        public async Task<AuthResult> RegisterAsync(RegisterRequest request, string? acceptLanguageHeader, CancellationToken ct = default)
        {
            // Les DataAnnotations ne bornent que la longueur en caractères : complexité et plafond
            // BCrypt en octets (au-delà, troncature silencieuse) ne sont garantis que par la
            // politique, appliquée comme à la réinitialisation et au changement de mot de passe.
            PasswordPolicyResult policy = PasswordPolicy.Validate(request.Password);
            if (!policy.IsValid)
                return AuthResult.Fail(policy.Error!);

            string normalizedEmail = EmailNormalizer.Normalize(request.Email)!;

            // Pré-check best-effort : la vraie garantie d'unicité vient de
            // l'index unique DB sur User.Email (cf. migration EmailUniqueIndex),
            // qui couvre aussi le TOCTOU entre deux requêtes concurrentes.
            bool exists = await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.Email == normalizedEmail, ct);
            if (exists)
                return AuthResult.Fail(EmailTakenMessage);

            // Détection robuste de la langue depuis Accept-Language (cf. spec i18n §5.1).
            // Fixée uniquement à l'inscription ; ensuite seul le switcher la modifie.
            string detectedLanguage = _languageResolver.FromAcceptLanguage(acceptLanguageHeader);

            RegisterRequest normalized = request with { Email = normalizedEmail };

            User user;
            try
            {
                user = await UserFactory.CreateAndPersistAsync(
                    normalized,
                    _slugService,
                    _context,
                    configure: u => u.PreferredLanguage = detectedLanguage,
                    ct: ct);
            }
            catch (DbUpdateException)
            {
                // L'index unique DB a rejeté un doublon inséré entre le pré-check et le SaveChanges.
                if (await _context.Users.AsNoTracking().AnyAsync(u => u.Email == normalizedEmail, ct))
                    return AuthResult.Fail(EmailTakenMessage);
                throw;
            }

            AuthTokens tokens = await IssueTokensAsync(user, newSession: true);
            _asyncAuditLogger.Log("REGISTER", user.Id, $"User: {user.Email} registered and logged in (lang={user.PreferredLanguage})");
            return AuthResult.Ok(tokens);
        }

        private async Task<AuthTokens> IssueTokensAsync(User user, bool newSession)
        {
            string accessToken = _jwtService.GenerateToken(user);
            string refreshToken = newSession
                ? await _refreshService.StartSessionAsync(user)
                : await _refreshService.RotateAsync(user);
            return new AuthTokens(user.Id, user.Role, accessToken, refreshToken);
        }
    }
}
