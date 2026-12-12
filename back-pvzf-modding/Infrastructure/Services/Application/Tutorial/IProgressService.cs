using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public interface IProgressService
    {
        /// <summary>
        /// Progression de l'utilisateur, optionnellement restreinte aux mini-cours d'un module.
        /// Seuls les mini-cours visibles de l'utilisateur sont renvoyés (cf. ContentVisibility).
        /// </summary>
        Task<IReadOnlyList<LessonProgressItem>> GetForUser(int userId, string? userRole, string? moduleSlug = null);

        /// <summary>
        /// Upsert : crée ou met à jour la ligne (UserId, LessonId) avec l'état et UpdatedAt.
        /// Échoue (NotFound) si le mini-cours est introuvable ou invisible pour l'utilisateur.
        /// </summary>
        Task<ServiceResult> Set(int userId, string? userRole, int lessonId, LessonProgressState state);

        /// <summary>Supprime la progression d'un mini-cours pour l'utilisateur (idempotent).</summary>
        Task<ServiceResult> Clear(int userId, int lessonId);
    }
}
