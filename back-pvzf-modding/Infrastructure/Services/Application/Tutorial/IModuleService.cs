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
        /// Modules PUBLIÉS d'un auteur (par slug), toutes langues, ordonnés par date de création
        /// décroissante. Vue publique : aucun brouillon n'est exposé quel que soit l'appelant.
        /// </summary>
        Task<IReadOnlyList<ModuleListItem>> ListByAuthor(string authorSlug);

        /// <summary>
        /// Rattache le module <paramref name="moduleId"/> au groupe de traduction du module cible
        /// (créé si besoin). Refuse deux modules de même langue. MODDER+ ou auteur.
        /// </summary>
        Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int moduleId, LinkTranslationRequest req);

        /// <summary>
        /// Crée une version traduite du module <paramref name="sourceModuleId"/> dans
        /// <paramref name="targetLanguage"/> : nouveau module brouillon amorcé sur le titre/résumé
        /// source, rattaché au même groupe de traduction. Ne clone pas les mini-cours/blocs.
        /// MODDER+ ou auteur. Data = version créée.
        /// </summary>
        Task<ServiceResult<CreatedTranslation>> CreateTranslation(int actorId, string? actorRole, int sourceModuleId, string? targetLanguage);

        /// <summary>
        /// Langues disponibles d'un groupe de traduction (par slug de module). Inclut les brouillons
        /// pour un appelant MODDER+/auteur, publiées seulement sinon. Null = module introuvable.
        /// </summary>
        Task<IReadOnlyList<TranslationLink>?> ListTranslations(string slug, int? actorId, string? actorRole);

        /// <summary>
        /// Modules candidats à lier comme traduction du module <paramref name="sourceModuleId"/> :
        /// de langue <paramref name="language"/>, HORS du groupe de traduction de la source (et
        /// distincts d'elle), dont le titre matche <paramref name="search"/> (insensible casse ;
        /// vide -> N plus récents). Liste allégée bornée. Vide si la source est introuvable ou si
        /// la langue cible == langue source.
        /// </summary>
        Task<IReadOnlyList<ModuleTranslationCandidate>> SearchModulesForTranslation(
            int sourceModuleId, string? language, string? search);
    }
}
