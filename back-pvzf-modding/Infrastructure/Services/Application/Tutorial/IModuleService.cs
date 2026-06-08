using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public interface IModuleService
    {
        /// <summary>Crée un module. Data = slug généré.</summary>
        Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateModuleRequest req);

        Task<ServiceResult> Update(int actorId, string? actorRole, int moduleId, UpdateModuleRequest req);

        /// <summary>Suppression réservée à ADMIN+ (destructive). Cascade sur les lessons.</summary>
        Task<ServiceResult> Delete(int actorId, string? actorRole, int moduleId);

        /// <summary>Réécrit l'ordre des modules du cursus selon la liste fournie.</summary>
        Task<ServiceResult> Reorder(int actorId, string? actorRole, ReorderRequest req);

        /// <summary>Module publié + ses mini-cours. Brouillons visibles uniquement MODDER+ avec includeDrafts.</summary>
        Task<ModuleDetail?> GetBySlug(string slug, string? actorRole, bool includeDrafts);

        /// <summary>Cursus = modules ordonnés, filtrés par langue/statut.</summary>
        Task<IReadOnlyList<ModuleListItem>> ListCurriculum(TutorialQuery query, string? actorRole);

        /// <summary>
        /// Rattache le module <paramref name="moduleId"/> au groupe de traduction du module cible
        /// (créé si besoin). Refuse deux modules de même langue. MODDER+ ou auteur.
        /// </summary>
        Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int moduleId, LinkTranslationRequest req);
    }
}
