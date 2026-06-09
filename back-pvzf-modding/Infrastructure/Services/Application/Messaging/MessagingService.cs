using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.API_Layer.Hubs.Core;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    /// <summary>
    /// Messagerie privée réservée aux amis. Toute lecture/écriture vérifie l'appartenance
    /// à la conversation côté service : le front n'est jamais une source de confiance.
    /// </summary>
    public class MessagingService : IMessagingService
    {
        private const int PreviewLength = 140;

        // Throttle anti-burst aligné sur Discord (5 messages / 5 s par salon).
        // Le RateLimit(30,1) de l'endpoint plafonne le débit moyen à la minute mais
        // laisse passer un pic de spam ; ce garde-fou attrape la rafale courte.
        private const int BurstMaxMessages = 5;
        private static readonly TimeSpan BurstWindow = TimeSpan.FromSeconds(5);

        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly IPresenceTracker _presence;
        private readonly IHubContext<NotificationHub> _hub;
        private readonly IRateLimiter _rateLimiter;

        public MessagingService(
            AppDbContext context,
            INotificationService notificationService,
            IPresenceTracker presence,
            IHubContext<NotificationHub> hub,
            IRateLimiter rateLimiter)
        {
            _context = context;
            _notificationService = notificationService;
            _presence = presence;
            _hub = hub;
            _rateLimiter = rateLimiter;
        }

        public async Task<ServiceResult<ConversationDto>> GetOrCreateConversation(int actorId, int otherUserId)
        {
            if (actorId == otherUserId)
                return ServiceResult<ConversationDto>.Fail("Impossible de démarrer une conversation avec vous-même.");

            bool otherExists = await _context.Users.AnyAsync(u => u.Id == otherUserId);
            if (!otherExists)
                return ServiceResult<ConversationDto>.Fail("Utilisateur introuvable.");

            if (!await AreFriends(actorId, otherUserId))
                return ServiceResult<ConversationDto>.Fail("Vous devez être amis pour échanger des messages.");

            (int aId, int bId) = OrderPair(actorId, otherUserId);

            Conversation? conversation = await _context.Conversations
                .FirstOrDefaultAsync(c => c.ParticipantAId == aId && c.ParticipantBId == bId);

            if (conversation == null)
            {
                DateTime now = DateTime.UtcNow;
                conversation = new Conversation
                {
                    ParticipantAId = aId,
                    ParticipantBId = bId,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _context.Conversations.Add(conversation);
                await _context.SaveChangesAsync();
            }

            ConversationDto dto = await ProjectConversation(actorId, conversation.Id);
            return ServiceResult<ConversationDto>.Ok("Conversation prête.", dto);
        }

        public async Task<ServiceResult<MessageDto>> SendMessage(int actorId, string? actorRole, int conversationId, string body)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<MessageDto>.Fail("Action non autorisée.");

            string? trimmed = body?.Trim();
            if (string.IsNullOrEmpty(trimmed))
                return ServiceResult<MessageDto>.Fail("Le message est vide.");

            if (trimmed.Length > Message.MaxBodyLength)
                return ServiceResult<MessageDto>.Fail($"Le message dépasse {Message.MaxBodyLength} caractères.");

            Conversation? conversation = await _context.Conversations
                .FirstOrDefaultAsync(c => c.Id == conversationId);

            if (conversation == null || !IsMember(conversation, actorId))
                return ServiceResult<MessageDto>.Fail("Conversation introuvable.");

            // Garde-fou anti-spam en rafale (5 / 5 s par expéditeur et par conversation),
            // évalué après les validations métier pour ne pas consommer le quota sur un
            // message rejeté. La fenêtre courte complète le RateLimit(30,1) de l'endpoint.
            string burstKey = $"msg-burst:{actorId}:{conversation.Id}";
            if (!_rateLimiter.IsAllowed(burstKey, BurstMaxMessages, BurstWindow))
                return ServiceResult<MessageDto>.Fail(
                    "Tu envoies des messages trop vite, ralentis un instant.",
                    ServiceErrorKind.RateLimited);

            int recipientId = conversation.ParticipantAId == actorId
                ? conversation.ParticipantBId
                : conversation.ParticipantAId;

            DateTime now = DateTime.UtcNow;
            Message message = new()
            {
                ConversationId = conversation.Id,
                SenderId = actorId,
                Body = trimmed,
                CreatedAt = now
            };

            _context.Messages.Add(message);
            conversation.UpdatedAt = now;
            await _context.SaveChangesAsync();

            string? senderName = await _context.Users
                .Where(u => u.Id == actorId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync();

            // Compteur AUTORITATIF : total des non-lus du destinataire calculé après
            // persistance. Rend le badge front robuste aux events ratés / reconnexions
            // (le front applique cette valeur plutôt qu'un simple incrément optimiste).
            int recipientUnreadTotal = await CountUnread(recipientId);

            // PUSH TEMPS RÉEL — contrat front "message_received".
            await _hub.Clients.User(recipientId.ToString())
                .SendAsync("message_received", new
                {
                    message.Id,
                    ConversationId = conversation.Id,
                    SenderId = actorId,
                    SenderName = senderName,
                    Body = trimmed,
                    message.CreatedAt,
                    UnreadTotal = recipientUnreadTotal
                });

            // Hors-ligne -> notification persistée (badge / centre de notifications).
            if (!_presence.IsOnline(recipientId))
            {
                await _notificationService.CreateAsync(
                    recipientId,
                    NotificationTypes.NewMessage,
                    $"/messages/{conversation.Id}",
                    new Dictionary<string, string?> { ["actorName"] = senderName });
            }

            return ServiceResult<MessageDto>.Ok("Message envoyé.", ToDto(message));
        }

        public async Task<PagedResult<ConversationDto>> ListConversations(int actorId, int limit, int offset)
        {
            limit = limit <= 0 ? 20 : limit;
            offset = offset < 0 ? 0 : offset;

            IQueryable<Conversation> query = _context.Conversations
                .AsNoTracking()
                .Where(c => c.ParticipantAId == actorId || c.ParticipantBId == actorId);

            int total = await query.CountAsync();

            List<int> ids = await query
                .OrderByDescending(c => c.UpdatedAt)
                .Skip(offset)
                .Take(limit)
                .Select(c => c.Id)
                .ToListAsync();

            List<ConversationDto> items = new(ids.Count);
            foreach (int id in ids)
                items.Add(await ProjectConversation(actorId, id));

            return new PagedResult<ConversationDto>(items, total, limit, offset);
        }

        public async Task<ServiceResult<PagedResult<MessageDto>>> ListMessages(int actorId, int conversationId, int limit, int offset)
        {
            limit = limit <= 0 ? 30 : limit;
            offset = offset < 0 ? 0 : offset;

            if (!await IsMemberAsync(conversationId, actorId))
                return ServiceResult<PagedResult<MessageDto>>.Fail("Conversation introuvable.");

            IQueryable<Message> query = _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId);

            int total = await query.CountAsync();

            // Tri CreatedAt DESC : la fenêtre paginée renvoie les messages les plus récents
            // (offset=0 = dernière page). Le front réordonne en ASC pour l'affichage du fil.
            List<MessageDto> items = await query
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .Skip(offset)
                .Take(limit)
                .Select(m => new MessageDto(m.Id, m.ConversationId, m.SenderId, m.Body, m.CreatedAt, m.ReadAt))
                .ToListAsync();

            return ServiceResult<PagedResult<MessageDto>>.Ok(
                "OK", new PagedResult<MessageDto>(items, total, limit, offset));
        }

        public async Task<int?> MarkConversationRead(int actorId, int conversationId)
        {
            if (!await IsMemberAsync(conversationId, actorId))
                return null;

            DateTime now = DateTime.UtcNow;
            List<Message> unread = await _context.Messages
                .Where(m => m.ConversationId == conversationId
                            && m.SenderId != actorId
                            && m.ReadAt == null)
                .ToListAsync();

            foreach (Message m in unread)
                m.ReadAt = now;

            if (unread.Count > 0)
                await _context.SaveChangesAsync();

            return unread.Count;
        }

        public Task<int> CountUnread(int actorId) =>
            _context.Messages
                .AsNoTracking()
                .CountAsync(m => m.SenderId != actorId
                                 && m.ReadAt == null
                                 && (m.Conversation.ParticipantAId == actorId
                                     || m.Conversation.ParticipantBId == actorId));

        // ----------------------------- helpers -----------------------------

        private static (int a, int b) OrderPair(int x, int y) =>
            x < y ? (x, y) : (y, x);

        private static bool IsMember(Conversation c, int userId) =>
            c.ParticipantAId == userId || c.ParticipantBId == userId;

        private Task<bool> IsMemberAsync(int conversationId, int userId) =>
            _context.Conversations.AsNoTracking().AnyAsync(c =>
                c.Id == conversationId &&
                (c.ParticipantAId == userId || c.ParticipantBId == userId));

        private Task<bool> AreFriends(int a, int b) =>
            _context.FriendRequests.AsNoTracking().AnyAsync(fr =>
                fr.IsAccepted == true &&
                ((fr.RequestSenderId == a && fr.RequestGetterId == b) ||
                 (fr.RequestSenderId == b && fr.RequestGetterId == a)));

        private static MessageDto ToDto(Message m) =>
            new(m.Id, m.ConversationId, m.SenderId, m.Body, m.CreatedAt, m.ReadAt);

        /// <summary>
        /// Projette une conversation pour l'acteur : autre participant, dernier message
        /// (aperçu tronqué + date) et compteur de non-lus reçus.
        /// </summary>
        private async Task<ConversationDto> ProjectConversation(int actorId, int conversationId)
        {
            var head = await _context.Conversations
                .AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => new
                {
                    c.Id,
                    c.UpdatedAt,
                    Other = c.ParticipantAId == actorId ? c.ParticipantB : c.ParticipantA
                })
                .SingleAsync();

            var last = await _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .Select(m => new { m.Body, m.CreatedAt })
                .FirstOrDefaultAsync();

            int unread = await _context.Messages
                .AsNoTracking()
                .CountAsync(m => m.ConversationId == conversationId
                                 && m.SenderId != actorId
                                 && m.ReadAt == null);

            return new ConversationDto(
                head.Id,
                new ConversationUserDto(head.Other.Id, head.Other.Username, head.Other.Slug),
                last == null ? null : Preview(last.Body),
                last?.CreatedAt,
                unread,
                head.UpdatedAt);
        }

        private static string Preview(string body) =>
            body.Length <= PreviewLength ? body : body[..PreviewLength] + "…";
    }
}
