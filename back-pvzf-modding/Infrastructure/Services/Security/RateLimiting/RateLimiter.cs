using Microsoft.Extensions.Caching.Memory;

namespace BoilerplateJWT.Infrastructure.Services.Security.RateLimiting
{
    public class RateLimiter : IRateLimiter
    {
        /// <summary>
        /// Nombre de verrous (puissance de 2). Les clés sont réparties par empreinte : la mémoire
        /// reste bornée quel que soit le nombre de clés vues (une clé par IP × chemin ne doit pas
        /// faire grossir un dictionnaire jamais purgé).
        /// </summary>
        internal const int LockStripes = 256;

        private readonly IMemoryCache _cache;

        // Le couple lecture-incrément doit rester une section critique pour une clé donnée.
        // Garantie mono-instance uniquement : en déploiement multi-instances, le compteur doit
        // vivre dans un magasin distribué (Redis INCR + EXPIRE ou script Lua).
        private readonly object[] _stripes;

        public RateLimiter(IMemoryCache cache)
        {
            _cache = cache;
            _stripes = new object[LockStripes];
            for (int i = 0; i < _stripes.Length; i++)
                _stripes[i] = new object();
        }

        public bool IsAllowed(string key, int limit, TimeSpan window)
        {
            object gate = _stripes[(uint)StringComparer.Ordinal.GetHashCode(key) % LockStripes];

            lock (gate)
            {
                int count = _cache.GetOrCreate(key, entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = window;
                    return 0;
                });

                if (count >= limit)
                    return false;

                // Relative expiration preserves the original sliding-window semantics.
                _cache.Set(key, count + 1, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = window
                });
                return true;
            }
        }
    }
}
