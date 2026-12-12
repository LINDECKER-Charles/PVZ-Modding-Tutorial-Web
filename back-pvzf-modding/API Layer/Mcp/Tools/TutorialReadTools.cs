using System.ComponentModel;
using BoilerplateJWT.API_Layer.Dtos.Search;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.Application.Search;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>Lecture du cursus (modules, mini-cours et leurs blocs, historique de versions).</summary>
    [McpServerToolType]
    public sealed class TutorialReadTools(
        IMcpCallerAccessor callers,
        McpResponder responder,
        McpContentReader reader,
        ILessonService lessons,
        ISearchService search)
    {
        [McpServerTool(Name = "tutorial_list_modules", Title = "List tutorial modules", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Lists tutorial modules (curriculum order), drafts and archived modules included by default. " +
                     "A module has exactly one language. Paginated.")]
        [McpScope(McpScopes.TutorialRead)]
        public async Task<CallToolResult> ListModules(
            [Description("Language code (e.g. 'fr', 'en'); omit to list every language.")] string? language = null,
            [Description("Include drafts and archived modules (default true).")] bool includeDrafts = true,
            [Description("Page size, 1-100 (default 50).")] int limit = 50,
            [Description("Number of items to skip (default 0).")] int offset = 0)
        {
            IReadOnlyList<ModuleListItem> modules = await reader.ListModules(callers.Caller, language, includeDrafts);
            return responder.Page(modules, limit, offset);
        }

        [McpServerTool(Name = "tutorial_get_module", Title = "Get a tutorial module", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Returns a module (by slug) with its ordered lessons, drafts included.")]
        [McpScope(McpScopes.TutorialRead)]
        public async Task<CallToolResult> GetModule([Description("Module slug.")] string slug)
        {
            ModuleDetail? module = await reader.GetModule(callers.Caller, slug);
            return module == null ? responder.NotFound("Module") : responder.Data(module);
        }

        [McpServerTool(Name = "tutorial_get_lesson", Title = "Get a lesson", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Returns a lesson (by slug) with its ordered content blocks (see resource pvzf://docs/lesson-blocks), " +
                     "status, language, difficulty and previous/next navigation. Drafts included.")]
        [McpScope(McpScopes.TutorialRead)]
        public async Task<CallToolResult> GetLesson([Description("Lesson slug.")] string slug)
        {
            LessonDetail? lesson = await reader.GetLesson(callers.Caller, slug);
            if (lesson == null)
                return responder.NotFound("Lesson");

            // BodyMarkdown est l'agrégat texte (legacy) des blocs : omis pour ne pas doubler la sortie.
            return responder.Data(lesson with { BodyMarkdown = null! });
        }

        [McpServerTool(Name = "tutorial_search", Title = "Search published tutorials", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Full-text search across PUBLISHED lessons (title, summary, content). Use tutorial_list_modules to find drafts.")]
        [McpScope(McpScopes.TutorialRead)]
        public async Task<CallToolResult> Search(
            [Description("Search text.")] string query,
            [Description("Language code; omit for the default site language.")] string? language = null,
            [Description("Maximum results, 1-50 (default 20).")] int limit = 20)
        {
            SearchResult result = await search.Search(query, SearchScope.Tutorial, language, Math.Clamp(limit, 1, 50));
            return responder.Data(new { lessons = result.Lessons });
        }

        [McpServerTool(Name = "tutorial_list_lesson_versions", Title = "List lesson versions", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Lists the saved versions (snapshots taken before each update) of a lesson, newest first.")]
        [McpScope(McpScopes.TutorialRead)]
        public async Task<CallToolResult> ListVersions([Description("Lesson slug.")] string slug)
        {
            McpCaller caller = callers.Caller;
            LessonDetail? lesson = await reader.GetLesson(caller, slug);
            if (lesson == null)
                return responder.NotFound("Lesson");

            return responder.FromService(await lessons.GetVersions(caller.OwnerRole, lesson.Id), versions => versions);
        }

        [McpServerTool(Name = "tutorial_get_lesson_version", Title = "Get a lesson version", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Returns the full snapshot (title, summary, difficulty, blocks) of one saved version of a lesson.")]
        [McpScope(McpScopes.TutorialRead)]
        public async Task<CallToolResult> GetVersion(
            [Description("Lesson slug.")] string slug,
            [Description("Version number (see tutorial_list_lesson_versions).")] int versionNumber)
        {
            McpCaller caller = callers.Caller;
            LessonDetail? lesson = await reader.GetLesson(caller, slug);
            if (lesson == null)
                return responder.NotFound("Lesson");

            return responder.FromService(await lessons.GetVersion(caller.OwnerRole, lesson.Id, versionNumber), v => v);
        }
    }
}
