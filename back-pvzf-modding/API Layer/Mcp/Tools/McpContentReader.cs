using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>
    /// SEUL point d'appel MCP des lectures soumises à la règle de visibilité des brouillons
    /// (modules, mini-cours, sujets). Aucune règle n'est réimplémentée ici : les services applicatifs
    /// la portent et reçoivent l'identité du propriétaire du jeton (id + rôle relu en base). Si leurs
    /// signatures évoluent (identité explicite), seul ce fichier est à adapter.
    /// </summary>
    public sealed class McpContentReader(
        IModuleService modules,
        ILessonService lessons,
        ITopicService topics)
    {
        public Task<IReadOnlyList<ModuleListItem>> ListModules(McpCaller caller, string? language, bool includeDrafts) =>
            modules.ListCurriculum(
                new TutorialQuery(language, AllLanguages: string.IsNullOrWhiteSpace(language), IncludeDrafts: includeDrafts),
                caller.OwnerRole);

        public Task<ModuleDetail?> GetModule(McpCaller caller, string slug) =>
            modules.GetBySlug(slug, caller.OwnerRole, includeDrafts: true);

        public Task<LessonDetail?> GetLesson(McpCaller caller, string slug) =>
            lessons.GetBySlug(slug, caller.OwnerRole, includeDrafts: true);

        public Task<PagedResult<TopicListItem>> ListTopics(McpCaller caller, TopicQuery query) =>
            topics.List(query, caller.OwnerId);

        public Task<TopicDetail?> GetTopic(McpCaller caller, string slug) =>
            topics.GetBySlug(slug, caller.OwnerId, caller.OwnerRole);
    }
}
