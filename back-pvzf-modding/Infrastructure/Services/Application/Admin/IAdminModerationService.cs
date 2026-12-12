using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin
{
    /// <summary>Média utilisateur résolu pour service gaté : chemin physique absolu + content-type.</summary>
    public sealed record AdminUserMediaFile(string PhysicalPath, string ContentType);

    /// <summary>
    /// Agrégation en LECTURE SEULE des données sensibles d'un utilisateur pour la modération
    /// (feature 20) : messages privés et médias (forum, tutoriel, message privé, avatar).
    /// <para>
    /// Aucune écriture, aucune table de tracking : tout est requêté sur les tables existantes
    /// (Messages, Topics, Comments, ContentBlocks, Users). Les gardes d'autorisation (rang,
    /// <c>CanActOn</c>) et la journalisation d'audit restent à la charge de l'appelant (controller).
    /// </para>
    /// </summary>
    public interface IAdminModerationService
    {
        /// <summary>
        /// Messages privés ENVOYÉS par <paramref name="userId"/>, du plus récent au plus ancien,
        /// paginés, avec contexte de conversation (interlocuteur). Lecture seule.
        /// </summary>
        Task<PagedResult<AdminUserMessageItem>> GetUserMessages(int userId, int page, int pageSize);

        /// <summary>
        /// Toutes les images uploadées par <paramref name="userId"/>, toutes sources confondues
        /// (forum, tutoriel, message privé, avatar), du plus récent au plus ancien, paginées.
        /// Les sources forum/tutoriel sont bornées par la visibilité de <paramref name="viewer"/>
        /// (brouillons : ADMIN+ uniquement, cf. ContentVisibility). Lecture seule.
        /// </summary>
        Task<PagedResult<AdminUserMediaItem>> GetUserMedia(ContentViewer viewer, int userId, int page, int pageSize);

        /// <summary>
        /// Conversations privées auxquelles <paramref name="userId"/> participe (en tant que
        /// l'un des deux participants), triées par dernière activité décroissante, paginées.
        /// Lecture seule.
        /// </summary>
        Task<PagedResult<AdminUserConversationItem>> GetUserConversations(int userId, int page, int pageSize);

        /// <summary>
        /// Messages d'une conversation (fil COMPLET : envoyés ET reçus), du plus récent au plus
        /// ancien, paginés. Retourne null si <paramref name="userId"/> n'est pas participant de
        /// <paramref name="conversationId"/> (ou conversation inexistante). Lecture seule.
        /// </summary>
        Task<PagedResult<AdminConversationMessageItem>?> GetConversationMessages(
            int userId, int conversationId, int page, int pageSize);

        /// <summary>
        /// Résout le fichier physique d'un média listé par <see cref="GetUserMedia"/> ou
        /// <see cref="GetConversationMessages"/> pour l'aperçu authentifié de la vue modération
        /// (la diffusion statique n'est pas garantie en production, et l'endpoint média de
        /// messagerie est réservé aux membres de la conversation).
        /// <para>
        /// <paramref name="relativePath"/> est relatif à <c>wwwroot</c> et n'est servi que s'il
        /// désigne une IMAGE d'une catégorie d'upload autorisée : médias publics (forum, leçon,
        /// avatar, anciens schémas inclus) sans restriction, médias de message uniquement si
        /// <paramref name="userId"/> (l'utilisateur inspecté) est membre de la conversation.
        /// Retourne null sinon (chemin invalide, traversal, catégorie interdite, fichier absent).
        /// </para>
        /// </summary>
        Task<AdminUserMediaFile?> ResolveUserMediaFileAsync(int userId, string? relativePath);
    }
}
