using System.Collections.Concurrent;

namespace BoilerplateJWT.API_Layer.Hubs.Core
{
    /// <summary>
    /// Suivi de présence in-memory : userId -> nombre de connexions simultanées
    /// (plusieurs onglets/appareils). Singleton, thread-safe via <see cref="ConcurrentDictionary{TKey,TValue}"/>.
    /// Limite single-instance documentée sur <see cref="IPresenceTracker"/>.
    /// </summary>
    public sealed class PresenceTracker : IPresenceTracker
    {
        private readonly ConcurrentDictionary<int, int> _connections = new();

        public bool Connect(int userId)
        {
            bool isFirst = false;
            _connections.AddOrUpdate(
                userId,
                _ => { isFirst = true; return 1; },
                (_, count) => count + 1);
            return isFirst;
        }

        public bool Disconnect(int userId)
        {
            // Boucle de CAS : décrémente atomiquement, retire l'entrée à 0.
            while (_connections.TryGetValue(userId, out int count))
            {
                if (count <= 1)
                {
                    if (_connections.TryRemove(new KeyValuePair<int, int>(userId, count)))
                        return true;
                }
                else if (_connections.TryUpdate(userId, count - 1, count))
                {
                    return false;
                }
            }
            return true;
        }

        public bool IsOnline(int userId) => _connections.ContainsKey(userId);
    }
}
