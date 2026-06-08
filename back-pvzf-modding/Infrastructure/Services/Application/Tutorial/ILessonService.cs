using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public interface ILessonService
    {
        /// <summary>Crée un mini-cours dans un module. Data = slug généré.</summary>
        Task<ServiceResult<string>> Create(int actorId, string? actorRole, int moduleId, CreateLessonRequest req);

        Task<ServiceResult> Update(int actorId, string? actorRole, int lessonId, UpdateLessonRequest req);

        /// <summary>Suppression réservée à ADMIN+.</summary>
        Task<ServiceResult> Delete(int actorId, string? actorRole, int lessonId);

        /// <summary>Réécrit l'ordre des mini-cours d'un module.</summary>
        Task<ServiceResult> Reorder(int actorId, string? actorRole, int moduleId, ReorderRequest req);

        /// <summary>Mini-cours publié + navigation précédent/suivant. Brouillons : MODDER+ avec includeDrafts.</summary>
        Task<LessonDetail?> GetBySlug(string slug, string? actorRole, bool includeDrafts);
    }
}
