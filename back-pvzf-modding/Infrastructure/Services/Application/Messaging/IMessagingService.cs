using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    /// <summary>Fichier média physique résolu pour service gaté : chemin absolu + content-type.</summary>
    public sealed record MessageMediaFile(string PhysicalPath, string ContentType);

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

        /// <summary>
        /// Envoie une PHOTO dans une conversation dont l'acteur est membre. Mêmes garde-fous que
        /// <see cref="SendMessage"/> (BANNED, non-membre, anti-burst) plus la validation/optimisation
        /// de l'image (taille, format, WebP + variantes). Le média est stocké hors arborescence
        /// statique : seul l'endpoint média gaté y donne accès. Persiste un message
        /// <see cref="Domain.Entities.Users.MessageType.Image"/>, push SignalR live, ou notification hors-ligne.
        /// </summary>
        Task<ServiceResult<MessageDto>> SendImageMessage(int actorId, string? actorRole, int conversationId, IFormFile file);

        /// <summary>
        /// Résout le chemin physique d'un média de conversation pour service gaté.
        /// Vérifie l'appartenance de l'acteur à la conversation et neutralise tout path-traversal
        /// (le fichier doit résider directement sous <c>uploads/messages/{conversationId}</c>).
        /// Retourne null si non-membre, nom de fichier invalide, ou fichier absent.
        /// </summary>
        Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int conversationId, string fileName);

        Task<PagedResult<ConversationDto>> ListConversations(int actorId, int limit, int offset);

        Task<ServiceResult<PagedResult<MessageDto>>> ListMessages(int actorId, int conversationId, int limit, int offset);

        /// <summary>Marque comme lus les messages reçus non lus. Retourne le nombre marqué (ou null si non-membre).</summary>
        Task<int?> MarkConversationRead(int actorId, int conversationId);

        Task<int> CountUnread(int actorId);
    }
}
