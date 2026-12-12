using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Historique de versions des mini-cours : consultation, restauration et snapshot.
    /// Consommé par la façade <see cref="ILessonService"/> (les contrôleurs ne le voient pas).
    /// </summary>
    public interface ILessonVersioningService
    {
        /// <summary>
        /// Historique des versions (snapshots) du mini-cours, du plus récent au plus ancien. MODDER+,
        /// mini-cours visible de <paramref name="viewer"/> (cf. <see cref="ContentVisibility"/>).
        /// </summary>
        Task<ServiceResult<IReadOnlyList<LessonVersionListItem>>> GetVersions(ContentViewer viewer, int lessonId);

        /// <summary>Snapshot complet d'une version donnée. MODDER+, mini-cours visible de l'appelant.</summary>
        Task<ServiceResult<LessonVersionDetail>> GetVersion(ContentViewer viewer, int lessonId, int versionNumber);

        /// <summary>
        /// Restaure l'état d'une version : snapshot de l'état courant puis application du titre/résumé/
        /// difficulté/blocs de la version <paramref name="versionNumber"/>. MODDER+.
        /// </summary>
        Task<ServiceResult> RestoreVersion(int actorId, string? actorRole, int lessonId, int versionNumber);

        /// <summary>
        /// Capture l'état courant du mini-cours (titre/résumé/difficulté + blocs ordonnés sérialisés)
        /// comme nouvelle <see cref="LessonVersion"/>, numéro incrémenté. Suppose les blocs chargés.
        /// N'appelle PAS SaveChanges : le commit appartient à l'opération appelante (atomicité).
        /// </summary>
        Task SnapshotLesson(Lesson lesson, int editorId);
    }
}
