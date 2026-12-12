using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>
    /// SEUL point d'appel MCP des lectures soumises à la règle de visibilité des brouillons
    /// (modules, mini-cours, sujets). Aucune règle n'est réimplémentée ici : les services applicatifs
    /// la portent (<see cref="ContentVisibility"/>) et reçoivent l'identité du propriétaire du jeton
    /// (<see cref="ContentViewer"/> : id + rôle relu en base à chaque requête).
    /// </summary>
    public sealed class McpContentReader(
        IModuleService modules,
        ILessonService lessons,
        ITopicService topics)
    {
        public Task<IReadOnlyList<ModuleListItem>> ListModules(McpCaller caller, string? language, bool includeDrafts) =>
            modules.ListCurriculum(
                new TutorialQuery(language, AllLanguages: string.IsNullOrWhiteSpace(language), IncludeDrafts: includeDrafts),
                Viewer(caller));

        public Task<ModuleDetail?> GetModule(McpCaller caller, string slug) =>
            modules.GetBySlug(slug, Viewer(caller), includeDrafts: true);

        public Task<LessonDetail?> GetLesson(McpCaller caller, string slug) =>
            lessons.GetBySlug(slug, Viewer(caller), includeDrafts: true);

        public Task<ServiceResult<IReadOnlyList<LessonVersionListItem>>> GetLessonVersions(McpCaller caller, int lessonId) =>
            lessons.GetVersions(Viewer(caller), lessonId);

        public Task<ServiceResult<LessonVersionDetail>> GetLessonVersion(McpCaller caller, int lessonId, int versionNumber) =>
            lessons.GetVersion(Viewer(caller), lessonId, versionNumber);

        public Task<PagedResult<TopicListItem>> ListTopics(McpCaller caller, TopicQuery query) =>
            topics.List(query, caller.OwnerId);

        public Task<TopicDetail?> GetTopic(McpCaller caller, string slug) =>
            topics.GetBySlug(slug, caller.OwnerId, caller.OwnerRole);

        private static ContentViewer Viewer(McpCaller caller) => ContentViewer.Of(caller.OwnerId, caller.OwnerRole);
    }
}
