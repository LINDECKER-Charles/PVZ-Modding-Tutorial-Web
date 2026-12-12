using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public interface ILessonService
    {
        /// <summary>Crée un mini-cours dans un module. Data = slug généré.</summary>
        Task<ServiceResult<string>> Create(int actorId, string? actorRole, int moduleId, CreateLessonRequest req);

        /// <summary>
        /// Édition MODDER+. Un mini-cours non publié (ou porté par un module non publié) n'est
        /// éditable que par son auteur ou un ADMIN+ : sinon <see cref="ServiceErrorKind.NotFound"/>.
        /// </summary>
        Task<ServiceResult> Update(int actorId, string? actorRole, int lessonId, UpdateLessonRequest req);

        /// <summary>Suppression réservée à ADMIN+.</summary>
        Task<ServiceResult> Delete(int actorId, string? actorRole, int lessonId);

        /// <summary>Réécrit l'ordre des mini-cours d'un module.</summary>
        Task<ServiceResult> Reorder(int actorId, string? actorRole, int moduleId, ReorderRequest req);

        /// <summary>
        /// Crée (ou réutilise) le topic de discussion associé au mini-cours. Data = slug du topic.
        /// </summary>
        Task<ServiceResult<string>> CreateDiscussion(int actorId, string? actorRole, int lessonId);

        /// <summary>
        /// Mini-cours + navigation précédent/suivant, null s'il est absent ou invisible pour
        /// <paramref name="viewer"/> (cf. <see cref="ContentVisibility"/>). La navigation inclut les
        /// mini-cours non publiés visibles de l'appelant si <paramref name="includeDrafts"/> ou si le
        /// contenu consulté n'est lui-même pas publié.
        /// </summary>
        Task<LessonDetail?> GetBySlug(string slug, ContentViewer viewer, bool includeDrafts);

        /// <summary>Historique des versions (snapshots) du mini-cours, du plus récent au plus ancien. MODDER+.</summary>
        Task<ServiceResult<IReadOnlyList<LessonVersionListItem>>> GetVersions(ContentViewer viewer, int lessonId);

        /// <summary>Snapshot complet d'une version donnée. MODDER+.</summary>
        Task<ServiceResult<LessonVersionDetail>> GetVersion(ContentViewer viewer, int lessonId, int versionNumber);

        /// <summary>
        /// Restaure l'état d'une version : snapshot de l'état courant puis application du titre/résumé/
        /// difficulté/blocs de la version <paramref name="versionNumber"/>. MODDER+.
        /// </summary>
        Task<ServiceResult> RestoreVersion(int actorId, string? actorRole, int lessonId, int versionNumber);
    }
}
