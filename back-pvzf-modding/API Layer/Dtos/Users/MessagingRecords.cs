using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.API_Layer.Dtos.Users
{
    /// <summary>Aperçu de l'autre participant d'une conversation.</summary>
    public record ConversationUserDto(
        int Id,
        string? Username,
        string Slug,
        string? AvatarUrl);

    /// <summary>
    /// Contrat front : { id, otherUser:{ id, username, slug, avatarUrl? },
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
