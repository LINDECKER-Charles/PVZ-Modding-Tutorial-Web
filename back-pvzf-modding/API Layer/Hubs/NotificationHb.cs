using System.Security.Claims;
using BoilerplateJWT.API_Layer.Hubs.Core;
using BoilerplateJWT.Infrastructure.Services.Application.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace BoilerplateJWT.API_Layer.Hubs
{
    /// <summary>
    /// Point d'entrée temps réel partagé (notifications + messagerie). Tient à jour le
    /// registre de présence (<see cref="IPresenceTracker"/>) pour décider, côté service,
    /// d'un push live ou d'une notification persistée si le destinataire est hors-ligne.
    /// Sur les TRANSITIONS de présence (1re connexion / dernière déconnexion) il délègue à
    /// <see cref="IPresenceService"/> la persistance du dernier vu et la diffusion live
    /// (<c>presence_changed</c>) aux interlocuteurs de conversation.
    /// </summary>
    [Authorize]
    public class NotificationHub : Hub
    {
        private readonly IPresenceTracker _presence;
        private readonly IPresenceService _presenceService;
        private readonly ILogger<NotificationHub> _logger;

        public NotificationHub(
            IPresenceTracker presence,
            IPresenceService presenceService,
            ILogger<NotificationHub> logger)
        {
            _presence = presence;
            _presenceService = presenceService;
            _logger = logger;
        }

        public override async Task OnConnectedAsync()
        {
            if (TryGetUserId(out int userId) && _presence.Connect(userId))
            {
                // 1re connexion (pas un onglet additionnel) -> diffuse la présence « en ligne ».
                // Résilient : un échec de diffusion ne doit pas casser l'établissement de la connexion.
                try
                {
                    await _presenceService.OnUserOnlineAsync(userId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Diffusion présence en ligne échouée pour l'utilisateur {UserId}", userId);
                }
            }

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (TryGetUserId(out int userId) && _presence.Disconnect(userId))
            {
                // Dernière connexion fermée -> persiste le dernier vu + diffuse « hors-ligne ».
                try
                {
                    await _presenceService.OnUserOfflineAsync(userId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Diffusion présence hors-ligne échouée pour l'utilisateur {UserId}", userId);
                }
            }

            await base.OnDisconnectedAsync(exception);
        }

        private bool TryGetUserId(out int userId) =>
            int.TryParse(Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out userId);
    }
}
