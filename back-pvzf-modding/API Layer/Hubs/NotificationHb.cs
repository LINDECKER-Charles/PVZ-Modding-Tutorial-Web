using System.Security.Claims;
using BoilerplateJWT.API_Layer.Hubs.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BoilerplateJWT.API_Layer.Hubs
{
    /// <summary>
    /// Point d'entrée temps réel partagé (notifications + messagerie). Tient à jour le
    /// registre de présence (<see cref="IPresenceTracker"/>) pour décider, côté service,
    /// d'un push live ou d'une notification persistée si le destinataire est hors-ligne.
    /// </summary>
    [Authorize]
    public class NotificationHub : Hub
    {
        private readonly IPresenceTracker _presence;

        public NotificationHub(IPresenceTracker presence)
        {
            _presence = presence;
        }

        public override async Task OnConnectedAsync()
        {
            if (TryGetUserId(out int userId))
                _presence.Connect(userId);

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (TryGetUserId(out int userId))
                _presence.Disconnect(userId);

            await base.OnDisconnectedAsync(exception);
        }

        private bool TryGetUserId(out int userId) =>
            int.TryParse(Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out userId);
    }
}
