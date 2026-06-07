using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BoilerplateJWT.API_Layer.Hubs
{
    [Authorize]
    public class NotificationHub : Hub
    {
        // Rien ici pour l'instant
        // Le hub sert juste de point d’entrée
    }
}
