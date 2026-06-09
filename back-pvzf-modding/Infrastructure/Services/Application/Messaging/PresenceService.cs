using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    /// <summary>
    /// Implémentation de <see cref="IPresenceService"/>. Singleton : crée son propre scope DI
    /// par transition pour résoudre un <see cref="AppDbContext"/> (scoped) sans dépendre du
    /// scope éphémère de la connexion hub.
    /// </summary>
    public sealed class PresenceService : IPresenceService
    {
        /// <summary>Nom de l'event SignalR de changement de présence (contrat front).</summary>
        private const string PresenceChangedEvent = "presence_changed";

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHubContext<NotificationHub> _hub;

        public PresenceService(IServiceScopeFactory scopeFactory, IHubContext<NotificationHub> hub)
        {
            _scopeFactory = scopeFactory;
            _hub = hub;
        }

        public async Task OnUserOnlineAsync(int userId)
        {
            int[] peers = await LoadPeerIdsAsync(userId);
            if (peers.Length == 0)
                return;

            await BroadcastAsync(peers, userId, isOnline: true, lastSeenAt: null);
        }

        public async Task OnUserOfflineAsync(int userId)
        {
            DateTime now = DateTime.UtcNow;

            using IServiceScope scope = _scopeFactory.CreateScope();
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Persistance du dernier vu : UPDATE ciblé (ExecuteUpdate), sans matérialiser l'entité.
            await db.Users
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastSeenAt, now));

            int[] peers = await LoadPeerIdsAsync(db, userId);
            if (peers.Length == 0)
                return;

            await BroadcastAsync(peers, userId, isOnline: false, lastSeenAt: now);
        }

        /// <summary>
        /// Diffuse <c>presence_changed</c> aux seuls interlocuteurs (groupes utilisateur SignalR).
        /// Borné au nombre de conversations de l'utilisateur : pas de fan-out global.
        /// </summary>
        private Task BroadcastAsync(int[] peerIds, int userId, bool isOnline, DateTime? lastSeenAt)
        {
            var payload = new { UserId = userId, IsOnline = isOnline, LastSeenAt = lastSeenAt };
            IReadOnlyList<string> userIds = peerIds.Select(id => id.ToString()).ToArray();
            return _hub.Clients.Users(userIds).SendAsync(PresenceChangedEvent, payload);
        }

        private async Task<int[]> LoadPeerIdsAsync(int userId)
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return await LoadPeerIdsAsync(db, userId);
        }

        /// <summary>
        /// Ids des interlocuteurs de l'utilisateur (autre participant de chacune de ses conversations).
        /// Requête unique, projetée et distincte ; bornée par le nombre de conversations, indexée
        /// sur les colonnes participants.
        /// </summary>
        private static Task<int[]> LoadPeerIdsAsync(AppDbContext db, int userId) =>
            db.Conversations
                .AsNoTracking()
                .Where(c => c.ParticipantAId == userId || c.ParticipantBId == userId)
                .Select(c => c.ParticipantAId == userId ? c.ParticipantBId : c.ParticipantAId)
                .Distinct()
                .ToArrayAsync();
    }
}
