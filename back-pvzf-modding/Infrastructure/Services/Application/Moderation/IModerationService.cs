using BoilerplateJWT.API_Layer.Dtos;

namespace BoilerplateJWT.Infrastructure.Services.Application.Moderation
{
    /// <summary>
    /// Actions de modération réservées au rôle MODDER+ : masquage de contenu (distinct du
    /// soft-delete) et gel/dégel de compte. Toutes les gardes de hiérarchie (CanActOn) et
    /// l'audit sont appliqués ici, le controller ne fait que router. Cf. feature 05.
    /// </summary>
    public interface IModerationService
    {
        Task<ServiceResult> HideTopic(int actorId, string? actorRole, int topicId, string? reason);
        Task<ServiceResult> UnhideTopic(int actorId, string? actorRole, int topicId);

        Task<ServiceResult> HideComment(int actorId, string? actorRole, int commentId, string? reason);
        Task<ServiceResult> UnhideComment(int actorId, string? actorRole, int commentId);

        Task<ServiceResult> FreezeUser(int actorId, string? actorRole, int targetUserId, string? reason);
        Task<ServiceResult> UnfreezeUser(int actorId, string? actorRole, int targetUserId);
    }
}
