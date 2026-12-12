using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.API_Layer.Hubs.Core;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    /// <summary>
    /// Projections de la messagerie privée vers les DTO du contrat front. Les URL média sont
    /// résolues en endpoint gaté via <see cref="IMessageMediaService"/> (dépendant du contexte
    /// HTTP), d'où une classe instance plutôt qu'un mapper statique.
    /// </summary>
    public class MessagingProjections
    {
        private const int PreviewLength = 140;

        // Aperçu textuel des messages image dans la liste de conversations (pas de corps).
        private const string ImagePreviewToken = "📷";

        private readonly AppDbContext _context;
        private readonly IPresenceTracker _presence;
        private readonly IMessageMediaService _media;

        public MessagingProjections(
            AppDbContext context,
            IPresenceTracker presence,
            IMessageMediaService media)
        {
            _context = context;
            _presence = presence;
            _media = media;
        }

        /// <summary>Jeton public du type (aligné sur la persistance snake_case) : "text" | "image".</summary>
        public static string TypeToken(MessageType type) =>
            type == MessageType.Image ? "image" : "text";

        public MessageDto ToDto(Message m) =>
            ToDto(m.Id, m.ConversationId, m.SenderId, m.Type, m.Body, m.ImageUrl, m.Srcset, m.CreatedAt, m.ReadAt);

        /// <summary>
        /// Variante champ à champ pour les projections en deux temps (raw traduisible SQL puis
        /// mapping en mémoire : la résolution des URL média n'est pas exprimable dans l'arbre EF).
        /// </summary>
        public MessageDto ToDto(
            int id, int conversationId, int senderId, MessageType type, string body,
            string? imageUrl, string? srcset, DateTime createdAt, DateTime? readAt) =>
            new(id, conversationId, senderId,
                TypeToken(type), body,
                _media.MediaUrl(imageUrl), _media.RewriteSrcset(srcset),
                createdAt, readAt);

        /// <summary>
        /// Projette une conversation pour l'acteur : autre participant, dernier message
        /// (aperçu tronqué + date) et compteur de non-lus reçus.
        /// </summary>
        public async Task<ConversationDto> ProjectConversation(int actorId, int conversationId)
        {
            var head = await _context.Conversations
                .AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => new
                {
                    c.Id,
                    c.UpdatedAt,
                    OtherId = c.ParticipantAId == actorId ? c.ParticipantBId : c.ParticipantAId,
                    Other = c.ParticipantAId == actorId ? c.ParticipantB : c.ParticipantA
                })
                .SingleAsync();

            // Présence : instantané via le registre in-memory du hub (IPresenceTracker, singleton).
            // Aucune persistance — l'état reflète le moment de la projection (chargement / resync).
            bool otherOnline = _presence.IsOnline(head.OtherId);
            // Dernier vu persistant : pertinent uniquement hors-ligne (la présence live prime).
            DateTime? otherLastSeenAt = otherOnline ? null : head.Other.LastSeenAt;

            var last = await _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .Select(m => new { m.Type, m.Body, m.CreatedAt })
                .FirstOrDefaultAsync();

            int unread = await _context.Messages
                .AsNoTracking()
                .CountAsync(m => m.ConversationId == conversationId
                                 && m.SenderId != actorId
                                 && m.ReadAt == null);

            // Aperçu : un message image n'a pas de corps -> jeton dédié pour la liste.
            string? lastPreview = last == null
                ? null
                : last.Type == MessageType.Image ? ImagePreviewToken : Preview(last.Body);

            return new ConversationDto(
                head.Id,
                new ConversationUserDto(head.Other.Id, head.Other.Username, head.Other.Slug, head.Other.Role, otherOnline, otherLastSeenAt,
                    UserUploadPaths.IsUploadedAvatar(head.Other.PdpPath)),
                lastPreview,
                last?.CreatedAt,
                unread,
                head.UpdatedAt);
        }

        private static string Preview(string body) =>
            body.Length <= PreviewLength ? body : body[..PreviewLength] + "…";
    }
}
