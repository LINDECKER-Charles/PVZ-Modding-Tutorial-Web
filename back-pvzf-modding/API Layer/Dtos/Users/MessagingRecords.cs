using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.API_Layer.Dtos.Users
{
    /// <summary>
    /// Aperçu de l'autre participant d'une conversation. L'avatar est résolu côté front
    /// via le slug (endpoint blob public <c>/api/user/public/{slug}/pdp</c>) : on n'expose
    /// pas le chemin de fichier brut, non consommable directement en <c>&lt;img src&gt;</c>.
    /// <para>
    /// <paramref name="Role"/> (rôle public : <c>USER</c>/<c>MODDER</c>/<c>ADMIN</c>/<c>SUPER_ADMIN</c>)
    /// alimente la pastille de rôle front (<c>app-role-badge</c>). <paramref name="IsOnline"/> est un
    /// instantané de présence calculé via <c>IPresenceTracker</c> au moment de la projection (registre
    /// in-memory du hub temps réel) : reflète l'état au chargement / à la resynchronisation, pas un flux live.
    /// <paramref name="LastSeenAt"/> (UTC) est la dernière déconnexion persistée de l'interlocuteur, alimentant
    /// le « vu il y a X » côté front ; <c>null</c> quand l'interlocuteur est en ligne (présence live prioritaire)
    /// ou s'il ne s'est jamais connecté au hub.
    /// </para>
    /// <para>
    /// <paramref name="HasAvatar"/> : photo de profil uploadée ; sans elle, le front n'appelle pas l'endpoint
    /// d'avatar (qui répondrait 404) et affiche directement l'initiale.
    /// </para>
    /// </summary>
    public record ConversationUserDto(
        int Id,
        string? Username,
        string Slug,
        string Role,
        bool IsOnline,
        DateTime? LastSeenAt,
        bool HasAvatar);

    /// <summary>
    /// Contrat front : { id, otherUser:{ id, username, slug, role, isOnline },
    /// lastMessageBody, lastMessageAt, unreadCount, updatedAt, lastMessageType }.
    /// <para>
    /// <paramref name="LastMessageType"/> (<c>"text"</c>/<c>"image"</c>) : un dernier message image
    /// n'a pas de corps (<paramref name="LastMessageBody"/> null) ; le front en affiche le libellé
    /// localisé, comme pour les aperçus poussés en temps réel.
    /// </para>
    /// </summary>
    public record ConversationDto(
        int Id,
        ConversationUserDto OtherUser,
        string? LastMessageBody,
        DateTime? LastMessageAt,
        int UnreadCount,
        DateTime UpdatedAt,
        string? LastMessageType = null);

    /// <summary>
    /// Contrat front : { id, conversationId, senderId, type, body, imageUrl, srcset, createdAt, readAt }.
    /// <para>
    /// <paramref name="Type"/> vaut <c>"text"</c> ou <c>"image"</c> (snake_case, aligné sur la
    /// persistance). Pour un message image, <paramref name="ImageUrl"/> est l'URL ABSOLUE de l'endpoint
    /// média protégé (non énumérable, gaté par appartenance à la conversation) et <paramref name="Srcset"/>
    /// la chaîne <c>srcset</c> responsive ; <paramref name="Body"/> est vide. Null hors image.
    /// </para>
    /// </summary>
    public record MessageDto(
        int Id,
        int ConversationId,
        int SenderId,
        string Type,
        string Body,
        string? ImageUrl,
        string? Srcset,
        DateTime CreatedAt,
        DateTime? ReadAt);

    public record StartConversationRequest(
        [Required] int RecipientUserId);

    public record SendMessageRequest(
        [Required] int ConversationId,
        [Required, MaxLength(Message.MaxBodyLength)] string Body);
}
