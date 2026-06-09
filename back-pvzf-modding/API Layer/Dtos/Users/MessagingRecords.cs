using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.API_Layer.Dtos.Users
{
    /// <summary>
    /// Aperçu de l'autre participant d'une conversation. L'avatar est résolu côté front
    /// via le slug (endpoint blob public <c>/api/user/public/{slug}/pdp</c>) : on n'expose
    /// pas le chemin de fichier brut, non consommable directement en <c>&lt;img src&gt;</c>.
    /// </summary>
    public record ConversationUserDto(
        int Id,
        string? Username,
        string Slug);

    /// <summary>
    /// Contrat front : { id, otherUser:{ id, username, slug },
    /// lastMessageBody, lastMessageAt, unreadCount, updatedAt }.
    /// </summary>
    public record ConversationDto(
        int Id,
        ConversationUserDto OtherUser,
        string? LastMessageBody,
        DateTime? LastMessageAt,
        int UnreadCount,
        DateTime UpdatedAt);

    /// <summary>
    /// Contrat front : { id, conversationId, senderId, body, createdAt, readAt }.
    /// </summary>
    public record MessageDto(
        int Id,
        int ConversationId,
        int SenderId,
        string Body,
        DateTime CreatedAt,
        DateTime? ReadAt);

    public record StartConversationRequest(
        [Required] int RecipientUserId);

    public record SendMessageRequest(
        [Required] int ConversationId,
        [Required, MaxLength(Message.MaxBodyLength)] string Body);
}
