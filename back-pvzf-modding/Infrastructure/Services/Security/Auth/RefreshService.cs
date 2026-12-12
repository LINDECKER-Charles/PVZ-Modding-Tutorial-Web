using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    public class RefreshService : IRefreshService
    {
        private readonly AppDbContext _context;
        private readonly TimeSpan _sessionMaxAge;

        public RefreshService(AppDbContext context, IOptions<AuthSessionOptions>? options = null)
        {
            _context = context;
            _sessionMaxAge = (options?.Value ?? new AuthSessionOptions()).SessionMaxAge;
        }

        private async Task<string> CreateRefreshTokenAsync(User user, DateTime sessionExpiresAt)
        {
            // 256 bits via RandomNumberGenerator (cf. HexaToken).
            // Le plain token part côté client (cookie), seul le SHA-256 est stocké en base.
            string plain = HexaToken.GenerateHexToken(64);

            RefreshToken token = new RefreshToken
            {
                Token = TokenHasher.Hash(plain),
                ExpiresAt = Min(DateTime.UtcNow.Add(AuthSessionOptions.RefreshTokenLifetime), sessionExpiresAt),
                SessionExpiresAt = sessionExpiresAt,
                UserId = user.Id
            };

            _context.RefreshTokens.Add(token);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Index unique sur UserId (relation 1-1) : un login concurrent du même
                // user a inséré son token entre notre delete et notre insert. Sémantique
                // conservée (un seul RT actif, le dernier login gagne) : on purge le
                // token concurrent puis on retente une seule fois.
                _context.Entry(token).State = EntityState.Detached;
                await RemoveTokensForUserAsync(user.Id);
                _context.RefreshTokens.Add(token);
                await _context.SaveChangesAsync();
            }

            return plain;
        }

        public async Task<string> StartSessionAsync(User user)
        {
            await RemoveTrackedTokenAsync(user.RefreshToken);
            return await CreateRefreshTokenAsync(user, DateTime.UtcNow.Add(_sessionMaxAge));
        }

        public async Task<string> RotateAsync(User user)
        {
            // Sans session en cours (cas dégradé), la rotation ouvre une session neuve.
            DateTime sessionExpiresAt = user.RefreshToken?.SessionExpiresAt ?? DateTime.UtcNow.Add(_sessionMaxAge);
            await RemoveTrackedTokenAsync(user.RefreshToken);
            return await CreateRefreshTokenAsync(user, sessionExpiresAt);
        }

        private static DateTime Min(DateTime a, DateTime b) => a <= b ? a : b;

        public Task InvalidateRefreshTokenAsync(User user)
            => RemoveTrackedTokenAsync(user.RefreshToken);

        /// <summary>
        /// Supprime le RT déjà chargé (nav 1-1) en tolérant la course : si une requête
        /// concurrente (login/refresh/logout du même user) a déjà supprimé ou roté la
        /// ligne, le DELETE affecte 0 ligne et EF lève DbUpdateConcurrencyException.
        /// L'état cible "token absent" étant atteint, on détache l'entrée et on continue.
        /// </summary>
        private async Task RemoveTrackedTokenAsync(RefreshToken? token)
        {
            if (token == null)
                return;

            _context.RefreshTokens.Remove(token);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.Entry(token).State = EntityState.Detached;
            }
        }

        /// <summary>
        /// Purge tous les RT du user via load + Remove (et non ExecuteDelete : chemin
        /// emprunté au login, couvert par les tests InMemory qui ne le supportent pas).
        /// Tolère la suppression concurrente de la même manière que le delete principal.
        /// </summary>
        private async Task RemoveTokensForUserAsync(int userId)
        {
            List<RefreshToken> stale = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId)
                .ToListAsync();

            if (stale.Count == 0)
                return;

            _context.RefreshTokens.RemoveRange(stale);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                foreach (RefreshToken rt in stale)
                    _context.Entry(rt).State = EntityState.Detached;
            }
        }
    }
}
