using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public interface IModuleService
    {
        /// <summary>Crée un module. Data = slug généré.</summary>
        Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateModuleRequest req);

        /// <summary>
        /// Édition MODDER+. Un module non publié n'est éditable que par son auteur ou un ADMIN+ :
        /// pour tout autre appelant il est introuvable (<see cref="ServiceErrorKind.NotFound"/>).
        /// </summary>
        Task<ServiceResult> Update(int actorId, string? actorRole, int moduleId, UpdateModuleRequest req);

        /// <summary>Suppression réservée à ADMIN+ (destructive). Cascade sur les lessons.</summary>
        Task<ServiceResult> Delete(int actorId, string? actorRole, int moduleId);

        /// <summary>Réécrit l'ordre des modules du cursus selon la liste fournie.</summary>
        Task<ServiceResult> Reorder(int actorId, string? actorRole, ReorderRequest req);

        /// <summary>
        /// Module + ses mini-cours, null s'il est absent ou invisible pour <paramref name="viewer"/>
        /// (cf. <see cref="ContentVisibility"/> : non publié = auteur + ADMIN+). Les mini-cours non
        /// publiés visibles de l'appelant sont inclus si <paramref name="includeDrafts"/> ou si le
        /// module lui-même n'est pas publié.
        /// </summary>
        Task<ModuleDetail?> GetBySlug(string slug, ContentViewer viewer, bool includeDrafts);

        /// <summary>
        /// Cursus = modules ordonnés, filtrés par langue. Publiés seulement, sauf
        /// <c>IncludeDrafts</c> : s'y ajoutent les contenus non publiés visibles de <paramref name="viewer"/>.
        /// Les compteurs de mini-cours suivent la même règle.
        /// </summary>
        Task<IReadOnlyList<ModuleListItem>> ListCurriculum(TutorialQuery query, ContentViewer viewer);

        /// <summary>
        /// Modules PUBLIÉS d'un auteur (par slug), toutes langues, ordonnés par date de création
        /// décroissante. Vue publique : aucun brouillon n'est exposé quel que soit l'appelant.
        /// </summary>
        Task<IReadOnlyList<ModuleListItem>> ListByAuthor(string authorSlug);
    }
}
