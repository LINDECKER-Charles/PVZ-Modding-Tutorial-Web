using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.Infrastructure.Services.External.Notification
{
    public interface INotificationService
    {
        /// <summary>
        /// Crée une notification i18n-safe : le <paramref name="type"/> (clé) + les
        /// <paramref name="metadata"/> d'interpolation pilotent la traduction côté front.
        /// Le <c>Message</c> persisté est un fallback EN neutre dérivé du type.
        /// </summary>
        Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null);

        /// <summary>Surcharge legacy à message explicite (compat ; préférer la version metadata).</summary>
        Task CreateAsync(int userId, string type, string message, string? link = null);

        Task<PagedResult<NotificationDto>> ListForUser(int userId, int limit, int offset);

        Task<int> CountUnread(int userId);

        Task<bool> MarkRead(int userId, int notificationId);

        Task MarkAllRead(int userId);

        Task MarkAsReadAsync(int userId, int notificationId);

        Task MarkAllAsReadAsync(int userId);

        Task ClearAllAsync(int userId);

        Task<List<Domain.Entities.Users.Notification>> GetUserNotifications(int userId);
    }
}
