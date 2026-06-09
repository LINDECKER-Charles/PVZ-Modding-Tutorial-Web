using System.Text.Json;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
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

        public async Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null)
        {
            string? metadataJson = metadata is { Count: > 0 }
                ? JsonSerializer.Serialize(metadata)
                : null;

            await PersistAndPushAsync(userId, type, FallbackMessage(type), link, metadataJson);
        }

        public async Task CreateAsync(int userId, string type, string message, string? link = null)
        {
            await PersistAndPushAsync(userId, type, message, link, metadataJson: null);
        }

        private async Task PersistAndPushAsync(int userId, string type, string message, string? link, string? metadataJson)
        {
            var notification = new Domain.Entities.Users.Notification
            {
                UserId = userId,
                Type = type,
                Message = message,
                Link = link,
                MetadataJson = metadataJson,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            // PUSH TEMPS RÉEL — contrat front : { id, type, message, link, metadataJson, createdAt, isRead }.
            await _hub.Clients.User(userId.ToString())
                .SendAsync("notification_received", new
                {
                    notification.Id,
                    notification.Type,
                    notification.Message,
                    notification.Link,
                    notification.MetadataJson,
                    notification.CreatedAt,
                    notification.IsRead
                });
        }

        /// <summary>
        /// Fallback EN neutre indexé sur la clé de type. Volontairement sans paramètres :
        /// la version localisée et interpolée est rendue côté front à partir de Type + MetadataJson.
        /// </summary>
        private static string FallbackMessage(string type) => type switch
        {
            NotificationTypes.TopicComment => "New comment on your topic",
            NotificationTypes.CommentReply => "Someone replied to your comment",
            NotificationTypes.TopicVote => "Someone upvoted your topic",
            NotificationTypes.FriendRequest => "You received a friend request",
            NotificationTypes.FriendAccept => "Your friend request was accepted",
            NotificationTypes.NewMessage => "You have a new message",
            NotificationTypes.ContentHidden => "Your content was hidden by a moderator",
            NotificationTypes.AccountFrozen => "Your account has been frozen",
            NotificationTypes.AccountUnfrozen => "Your account has been unfrozen",
            _ => "You have a new notification"
        };

        public async Task<PagedResult<NotificationDto>> ListForUser(int userId, int limit, int offset)
        {
            limit = limit <= 0 ? 20 : limit;
            offset = offset < 0 ? 0 : offset;

            IQueryable<Domain.Entities.Users.Notification> query = _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserId == userId);

            int total = await query.CountAsync();

            List<NotificationDto> items = await query
                .OrderByDescending(n => n.CreatedAt)
                .Skip(offset)
                .Take(limit)
                .Select(n => new NotificationDto(
                    n.Id, n.Type, n.Message, n.Link, n.MetadataJson, n.IsRead, n.CreatedAt))
                .ToListAsync();

            return new PagedResult<NotificationDto>(items, total, limit, offset);
        }

        public Task<int> CountUnread(int userId) =>
            _context.Notifications
                .AsNoTracking()
                .CountAsync(n => n.UserId == userId && !n.IsRead);

        public async Task<bool> MarkRead(int userId, int notificationId)
        {
            // Filtrage strict par userId : un id qui n'appartient pas à l'appelant ne matche pas.
            var notif = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId);

            if (notif == null)
                return false;

            if (!notif.IsRead)
            {
                notif.IsRead = true;
                await _context.SaveChangesAsync();
            }

            return true;
        }

        public async Task MarkAllRead(int userId)
        {
            List<Domain.Entities.Users.Notification> unread = await _context.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ToListAsync();

            if (unread.Count == 0)
                return;

            foreach (var notif in unread)
                notif.IsRead = true;

            await _context.SaveChangesAsync();
        }

        public Task MarkAsReadAsync(int userId, int notificationId) => MarkRead(userId, notificationId);

        public Task MarkAllAsReadAsync(int userId) => MarkAllRead(userId);

        public async Task ClearAllAsync(int userId)
        {
            List<Domain.Entities.Users.Notification> notifs = await _context.Notifications
                .Where(n => n.UserId == userId)
                .ToListAsync();

            _context.Notifications.RemoveRange(notifs);
            await _context.SaveChangesAsync();
        }

        public async Task<List<Domain.Entities.Users.Notification>> GetUserNotifications(int userId)
        {
            return await _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();
        }
    }
}
