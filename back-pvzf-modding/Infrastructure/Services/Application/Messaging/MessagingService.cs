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
    /// Façade : la gestion des médias est déléguée à <see cref="IMessageMediaService"/> et
    /// les projections DTO à <see cref="MessagingProjections"/>.
    /// </summary>
    public class MessagingService : IMessagingService
    {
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
        private readonly IMessageMediaService _media;
        private readonly MessagingProjections _projections;

        public MessagingService(
            AppDbContext context,
            INotificationService notificationService,
            IPresenceTracker presence,
            IHubContext<NotificationHub> hub,
            IRateLimiter rateLimiter,
            IMessageMediaService media,
            MessagingProjections projections)
        {
            _context = context;
            _notificationService = notificationService;
            _presence = presence;
            _hub = hub;
            _rateLimiter = rateLimiter;
            _media = media;
            _projections = projections;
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

            ConversationDto dto = await _projections.ProjectConversation(actorId, conversation.Id);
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

            DateTime now = DateTime.UtcNow;
            Message message = new()
            {
                ConversationId = conversation.Id,
                SenderId = actorId,
                Type = MessageType.Text,
                Body = trimmed,
                CreatedAt = now
            };

            _context.Messages.Add(message);
            conversation.UpdatedAt = now;
            await _context.SaveChangesAsync();

            await DispatchAsync(conversation, actorId, message);
            return ServiceResult<MessageDto>.Ok("Message envoyé.", _projections.ToDto(message));
        }

        public async Task<ServiceResult<MessageDto>> SendImageMessage(int actorId, string? actorRole, int conversationId, IFormFile file)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<MessageDto>.Fail("Action non autorisée.");

            if (file == null || file.Length == 0)
                return ServiceResult<MessageDto>.Fail("Aucune image fournie.");

            if (file.Length > IMessageMediaService.MaxImageSizeBytes)
                return ServiceResult<MessageDto>.Fail("L'image dépasse la taille maximale autorisée (10 Mo).");

            Conversation? conversation = await _context.Conversations
                .FirstOrDefaultAsync(c => c.Id == conversationId);

            if (conversation == null || !IsMember(conversation, actorId))
                return ServiceResult<MessageDto>.Fail("Conversation introuvable.");

            // Même garde-fou anti-burst que le texte (par expéditeur et par conversation).
            string burstKey = $"msg-burst:{actorId}:{conversation.Id}";
            if (!_rateLimiter.IsAllowed(burstKey, BurstMaxMessages, BurstWindow))
                return ServiceResult<MessageDto>.Fail(
                    "Tu envoies des messages trop vite, ralentis un instant.",
                    ServiceErrorKind.RateLimited);

            string originalPath;
            try
            {
                originalPath = await _media.UploadAsync(file, actorId, conversation.Id);
            }
            catch (ArgumentException ex)
            {
                // Fichier invalide (format/signature/MIME) : échec métier 400, pas une 500.
                return ServiceResult<MessageDto>.Fail(ex.Message);
            }

            // Pas de dérivés WebP/srcset ici : une image de message privé est servie via un endpoint
            // gaté à un seul destinataire (jamais publique ni indexée SEO), affichée dans une bulle de
            // conversation. Le coût ImageSharp + les variantes responsive seraient sans bénéfice — on
            // sert l'original tel quel.
            DateTime now = DateTime.UtcNow;
            Message message = new()
            {
                ConversationId = conversation.Id,
                SenderId = actorId,
                Type = MessageType.Image,
                Body = string.Empty,
                ImageUrl = originalPath,
                Srcset = null,
                CreatedAt = now
            };

            _context.Messages.Add(message);
            conversation.UpdatedAt = now;
            await _context.SaveChangesAsync();

            await DispatchAsync(conversation, actorId, message);
            return ServiceResult<MessageDto>.Ok("Image envoyée.", _projections.ToDto(message));
        }

        /// <summary>
        /// Notification commune après persistance d'un message (texte ou image) : calcule le compteur
        /// autoritatif, pousse l'event SignalR "message_received" au destinataire, et persiste une
        /// notification hors-ligne. Centralise le contrat temps réel pour les deux modes d'envoi.
        /// </summary>
        private async Task DispatchAsync(Conversation conversation, int actorId, Message message)
        {
            int recipientId = conversation.ParticipantAId == actorId
                ? conversation.ParticipantBId
                : conversation.ParticipantAId;

            string? senderName = await _context.Users
                .Where(u => u.Id == actorId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync();

            // Compteur AUTORITATIF : total des non-lus du destinataire calculé après
            // persistance. Rend le badge front robuste aux events ratés / reconnexions
            // (le front applique cette valeur plutôt qu'un simple incrément optimiste).
            int recipientUnreadTotal = await CountUnread(recipientId);

            // PUSH TEMPS RÉEL — contrat front "message_received". Les URL média sont déjà
            // résolues en endpoint gaté (absolu) pour être directement consommables côté front.
            await _hub.Clients.User(recipientId.ToString())
                .SendAsync("message_received", new
                {
                    message.Id,
                    ConversationId = conversation.Id,
                    SenderId = actorId,
                    SenderName = senderName,
                    Type = MessagingProjections.TypeToken(message.Type),
                    message.Body,
                    ImageUrl = _media.MediaUrl(message.ImageUrl),
                    Srcset = _media.RewriteSrcset(message.Srcset),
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
                items.Add(await _projections.ProjectConversation(actorId, id));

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
            // Projection en deux temps : raw (traduisible SQL) puis mapping en mémoire (résolution
            // des URL média en endpoint gaté, non exprimable dans l'arbre EF).
            var rows = await query
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .Skip(offset)
                .Take(limit)
                .Select(m => new { m.Id, m.ConversationId, m.SenderId, m.Type, m.Body, m.ImageUrl, m.Srcset, m.CreatedAt, m.ReadAt })
                .ToListAsync();

            List<MessageDto> items = rows
                .Select(m => _projections.ToDto(
                    m.Id, m.ConversationId, m.SenderId, m.Type, m.Body,
                    m.ImageUrl, m.Srcset, m.CreatedAt, m.ReadAt))
                .ToList();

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

        public Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int ownerId, int conversationId, string fileName) =>
            _media.ResolveMediaAsync(actorId, ownerId, conversationId, fileName);

        public Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int conversationId, string fileName) =>
            _media.ResolveMediaAsync(actorId, conversationId, fileName);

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
    }
}
