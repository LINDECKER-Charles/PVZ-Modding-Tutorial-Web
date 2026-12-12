using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    /// <summary>État d'autorisation courant d'un compte, tel qu'en base.</summary>
    public sealed record AccountState(string Role)
    {
        /// <summary>Banni ou gelé (le gel pose le rôle BANNED).</summary>
        public bool IsLockedOut => Role == Roles.Banned;
    }

    /// <summary>
    /// Rôle et statut d'un compte relus en base, avec un cache court : le jeton d'accès porte
    /// le rôle de son émission, valable jusqu'à 5 min après une rétrogradation ou un gel.
    /// Toute mutation de rôle ou de statut évince l'entrée (<see cref="Evict"/>) : l'effet est
    /// immédiat sur cette instance, borné à <see cref="Lifetime"/> sinon.
    /// </summary>
    public interface IAccountStateCache
    {
        Task<AccountState?> GetAsync(int userId, CancellationToken ct = default);

        void Evict(int userId);
    }

    public sealed class AccountStateCache : IAccountStateCache
    {
        internal static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(15);

        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;

        public AccountStateCache(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        public async Task<AccountState?> GetAsync(int userId, CancellationToken ct = default)
        {
            if (_cache.TryGetValue(Key(userId), out AccountState? cached))
                return cached;

            AccountState? state = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new AccountState(u.Role))
                .FirstOrDefaultAsync(ct);

            // Un compte absent n'est pas mis en cache : rien à servir, rien à invalider.
            if (state != null)
                _cache.Set(Key(userId), state, Lifetime);
            return state;
        }

        public void Evict(int userId) => _cache.Remove(Key(userId));

        private static string Key(int userId) => $"account-state:{userId}";
    }
}
