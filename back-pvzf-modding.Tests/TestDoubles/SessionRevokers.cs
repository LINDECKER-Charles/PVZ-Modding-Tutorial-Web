using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.Extensions.Caching.Memory;

namespace BoilerplateJWT.Tests.TestDoubles
{
    /// <summary>Révocateur réel sur la base de test (chemin compatible EF InMemory).</summary>
    public static class SessionRevokers
    {
        public static AccountSessionRevoker Real(AppDbContext db, IAuditLogger audit) =>
            new(db, new AccountStateCache(db, new MemoryCache(new MemoryCacheOptions())), audit, TimeProvider.System);
    }

    /// <summary>Enregistre les révocations demandées, pour les tests de contrôleur.</summary>
    public sealed class RecordingSessionRevoker : IAccountSessionRevoker
    {
        public List<(int UserId, int? ActorId, string Reason)> Revoked { get; } = new();
        public List<int> Refreshed { get; } = new();

        public Task RevokeAllAsync(int userId, int? actorId, string reason, CancellationToken ct = default)
        {
            Revoked.Add((userId, actorId, reason));
            return Task.CompletedTask;
        }

        public void RefreshAccountState(int userId) => Refreshed.Add(userId);
    }
}
