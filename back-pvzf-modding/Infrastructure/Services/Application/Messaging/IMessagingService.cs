using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    public interface IMessagingService
    {
        /// <summary>
        /// Récupère ou crée (idempotent) la conversation entre l'acteur et <paramref name="otherUserId"/>.
        /// Refuse soi-même et les non-amis (amitié acceptée requise).
        /// </summary>
        Task<ServiceResult<ConversationDto>> GetOrCreateConversation(int actorId, int otherUserId);

        /// <summary>
        /// Envoie un message dans une conversation dont l'acteur est membre. Refuse BANNED,
        /// non-membre, corps vide. Push SignalR live au destinataire, ou notification persistée s'il est hors-ligne.
        /// </summary>
        Task<ServiceResult<MessageDto>> SendMessage(int actorId, string? actorRole, int conversationId, string body);

        Task<PagedResult<ConversationDto>> ListConversations(int actorId, int limit, int offset);

        Task<ServiceResult<PagedResult<MessageDto>>> ListMessages(int actorId, int conversationId, int limit, int offset);

        /// <summary>Marque comme lus les messages reçus non lus. Retourne le nombre marqué (ou null si non-membre).</summary>
        Task<int?> MarkConversationRead(int actorId, int conversationId);

        Task<int> CountUnread(int actorId);
    }
}
