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

        /// <summary>
        /// Crée (ou réutilise) le topic de discussion associé au mini-cours. Data = slug du topic.
        /// </summary>
        Task<ServiceResult<string>> CreateDiscussion(int actorId, string? actorRole, int lessonId);

        /// <summary>Mini-cours publié + navigation précédent/suivant. Brouillons : MODDER+ avec includeDrafts.</summary>
        Task<LessonDetail?> GetBySlug(string slug, string? actorRole, bool includeDrafts);

        /// <summary>
        /// Rattache le mini-cours <paramref name="lessonId"/> au groupe de traduction du mini-cours
        /// dont le slug est <c>req.TargetSlug</c>. Crée un groupe si la cible n'en a pas. MODDER+ ou auteur.
        /// </summary>
        Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int lessonId, LinkTranslationRequest req);

        /// <summary>
        /// Langues disponibles d'un groupe de traduction (par slug de mini-cours). Inclut les
        /// brouillons pour un appelant MODDER+/auteur, publiées seulement sinon. Null = introuvable.
        /// </summary>
        Task<IReadOnlyList<TranslationLink>?> ListTranslations(string slug, int? actorId, string? actorRole);

        /// <summary>
        /// Duplique un mini-cours dans une langue cible (PP-T3) : copie brouillon (blocs inclus),
        /// même groupe de traduction, langue cible. Refuse un doublon de langue. MODDER+/auteur.
        /// Data = mini-cours dupliqué (slug pour redirection).
        /// </summary>
        Task<ServiceResult<CreatedLessonTranslation>> Translate(int actorId, string? actorRole, int lessonId, string? targetLanguage);

        /// <summary>Historique des versions (snapshots) du mini-cours, du plus récent au plus ancien. MODDER+.</summary>
        Task<ServiceResult<IReadOnlyList<LessonVersionListItem>>> GetVersions(string? actorRole, int lessonId);

        /// <summary>Snapshot complet d'une version donnée. MODDER+.</summary>
        Task<ServiceResult<LessonVersionDetail>> GetVersion(string? actorRole, int lessonId, int versionNumber);

        /// <summary>
        /// Restaure l'état d'une version : snapshot de l'état courant puis application du titre/résumé/
        /// difficulté/blocs de la version <paramref name="versionNumber"/>. MODDER+.
        /// </summary>
        Task<ServiceResult> RestoreVersion(int actorId, string? actorRole, int lessonId, int versionNumber);
    }
}
