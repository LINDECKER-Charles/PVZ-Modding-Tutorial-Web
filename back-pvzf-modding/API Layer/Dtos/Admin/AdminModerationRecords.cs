namespace BoilerplateJWT.API_Layer.Dtos.Admin
{
    /// <summary>
    /// Message privé d'un utilisateur, vue modération (lecture seule). <c>Body</c> est le
    /// texte brut ; pour un message image, <c>Body</c> est vide et <c>ImageUrl</c>/<c>Srcset</c>
    /// pointent l'endpoint média gaté (jamais une URL statique exploitable).
    /// <para>
    /// <c>OtherParticipantId</c>/<c>OtherParticipantUsername</c>/<c>OtherParticipantSlug</c>
    /// décrivent l'interlocuteur (contexte de conversation) — l'autre participant que
    /// l'expéditeur inspecté.
    /// </para>
    /// </summary>
    public record AdminUserMessageItem(
        int Id,
        int ConversationId,
        string Type,
        string Body,
        string? ImageUrl,
        string? Srcset,
        DateTime CreatedAt,
        DateTime? ReadAt,
        int OtherParticipantId,
        string? OtherParticipantUsername,
        string? OtherParticipantSlug);

    /// <summary>
    /// Source d'un média agrégé pour la vue modération. Jeton stable exposé tel quel à l'API
    /// (sérialisé en camelCase JSON, ex. <c>forum</c>, <c>tutorial</c>, <c>message</c>, <c>avatar</c>).
    /// </summary>
    public enum AdminMediaSource
    {
        Forum,
        Tutorial,
        Message,
        Avatar
    }

    /// <summary>
    /// Une image uploadée par un utilisateur, agrégée toutes sources confondues
    /// (forum, tutoriel, message privé, avatar). Lecture seule.
    /// <para>
    /// <c>Url</c> est prête à l'affichage : statique pour forum/tuto/avatar, endpoint gaté
    /// pour les médias de message. <c>Path</c> est le chemin de stockage relatif à
    /// <c>wwwroot</c>, consommé par l'aperçu authentifié
    /// (<c>GET /api/admin/users/{userId}/media/file</c>) — la diffusion statique n'étant pas
    /// garantie en production. <c>ResourceLink</c> pointe la ressource d'origine quand
    /// elle est navigable (slug de topic, conversation…), sinon null.
    /// </para>
    /// </summary>
    public record AdminUserMediaItem(
        AdminMediaSource Source,
        string Url,
        string Path,
        string? Srcset,
        DateTime CreatedAt,
        string? ResourceLink,
        string? Context);

    /// <summary>
    /// Conversation privée à laquelle un utilisateur inspecté participe, vue modération
    /// (lecture seule, RGPD). Décrit l'interlocuteur (l'autre participant) et un aperçu du
    /// dernier message. <c>LastMessageBody</c> est tronqué pour la liste ; le détail complet
    /// passe par l'endpoint messages de la conversation.
    /// </summary>
    public record AdminUserConversationItem(
        int ConversationId,
        int OtherParticipantId,
        string? OtherParticipantUsername,
        string? OtherParticipantSlug,
        string? LastMessageBody,
        DateTime? LastMessageAt,
        int MessageCount);

    /// <summary>
    /// Message d'une conversation inspectée, vue modération (lecture seule). Inclut les
    /// messages ENVOYÉS ET REÇUS (tout le fil), avec l'expéditeur pour distinguer les sens.
    /// Pour un message image, <c>Body</c> est vide et <c>ImageUrl</c>/<c>Srcset</c> pointent
    /// l'endpoint média gaté (jamais une URL statique exploitable) ; ce dernier exige d'être
    /// MEMBRE de la conversation, donc <c>ImagePath</c> (chemin de stockage relatif) permet à
    /// la vue modération de passer par l'aperçu authentifié
    /// (<c>GET /api/admin/users/{userId}/media/file</c>).
    /// </summary>
    public record AdminConversationMessageItem(
        int Id,
        int SenderId,
        string? SenderUsername,
        string? SenderSlug,
        string Type,
        string Body,
        string? ImageUrl,
        string? ImagePath,
        string? Srcset,
        DateTime CreatedAt,
        DateTime? ReadAt);
}
