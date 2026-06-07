namespace BoilerplateJWT.Infrastructure.Services.External.Notification
{
    public interface INotificationService
    {
        Task CreateAsync(int userId, string type, string message, string? link = null);

        Task MarkAsReadAsync(int userId, int notificationId);

        Task MarkAllAsReadAsync(int userId);

        Task ClearAllAsync(int userId);

        Task<List<Domain.Entities.Users.Notification>> GetUserNotifications(int userId);
    }
}