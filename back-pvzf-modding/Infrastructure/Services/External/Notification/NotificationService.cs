using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.External.Notification
{
    public class NotificationService : INotificationService
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<NotificationHub> _hub;

        public NotificationService(AppDbContext context, IHubContext<NotificationHub> hub)
        {
            _context = context;
            _hub = hub;
        }

        public async Task CreateAsync(int userId, string type, string message, string? link = null)
        {
            var notification = new Domain.Entities.Users.Notification
            {
                UserId = userId,
                Type = type,
                Message = message,
                Link = link,
                CreatedAt = DateTime.UtcNow
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            // PUSH TEMPS RÉEL
            await _hub.Clients.User(userId.ToString())
                .SendAsync("notification_received", new
                {
                    notification.Id,
                    notification.Type,
                    notification.Message,
                    notification.Link,
                    notification.CreatedAt
                });
        }

        public async Task<List<Domain.Entities.Users.Notification>> GetUserNotifications(int userId)
        {
            return await _context.Notifications
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();
        }

        public async Task MarkAsReadAsync(int userId, int notificationId)
        {
            var notif = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId);

            if (notif == null) return;

            notif.IsRead = true;
            await _context.SaveChangesAsync();
        }

        public async Task MarkAllAsReadAsync(int userId)
        {
            var notifs = await _context.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ToListAsync();

            foreach (var notif in notifs)
                notif.IsRead = true;

            await _context.SaveChangesAsync();
        }

        public async Task ClearAllAsync(int userId)
        {
            var notifs = await _context.Notifications
                .Where(n => n.UserId == userId)
                .ToListAsync();

            _context.Notifications.RemoveRange(notifs);
            await _context.SaveChangesAsync();
        }
    }
}