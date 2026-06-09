namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    /// <summary>
    /// Orchestration de la présence temps réel côté hub : transitions en ligne / hors-ligne
    /// d'un utilisateur, persistance du dernier vu et diffusion de l'event SignalR
    /// <c>presence_changed</c> à ses interlocuteurs de conversation.
    /// </summary>
    /// <remarks>
    /// Découple le hub (<c>NotificationHub</c>, transient par connexion) de l'accès base + diffusion :
    /// le service crée son propre scope DI (DbContext scoped) plutôt que de capturer celui,
    /// éphémère, de la connexion. La présence courante reste portée par <c>IPresenceTracker</c>
    /// (singleton in-memory) ; ce service ne fait qu'écrire le dernier vu et notifier.
    /// </remarks>
    public interface IPresenceService
    {
        /// <summary>
        /// Transition « en ligne » (première connexion de l'utilisateur au hub) : diffuse
        /// <c>presence_changed</c> { userId, isOnline = true, lastSeenAt = null } à ses interlocuteurs.
        /// </summary>
        Task OnUserOnlineAsync(int userId);

        /// <summary>
        /// Transition « hors-ligne » (dernière connexion fermée) : persiste <c>LastSeenAt</c> = now (UTC)
        /// et diffuse <c>presence_changed</c> { userId, isOnline = false, lastSeenAt } à ses interlocuteurs.
        /// </summary>
        Task OnUserOfflineAsync(int userId);
    }
}
