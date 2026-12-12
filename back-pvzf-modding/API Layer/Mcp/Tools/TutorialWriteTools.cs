using System.ComponentModel;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>
    /// Bloc de contenu d'un mini-cours soumis via MCP. L'ordre est celui du tableau ; seuls les champs
    /// du <c>type</c> choisi sont lus (cf. ressource <c>pvzf://docs/lesson-blocks</c>).
    /// </summary>
    public sealed record McpLessonBlock(
        [property: Description("Block type: markdown, code, video, callout, image, gallery or compare.")] ContentBlockType Type,
        [property: Description("markdown/callout: Markdown body.")] string? Markdown = null,
        [property: Description("code: source code.")] string? Code = null,
        [property: Description("code: language (csharp, cpp, c, lua, python, javascript, typescript, json, markup, xml, bash, glsl, hlsl, plaintext).")] string? Language = null,
        [property: Description("code: optional file name shown above the snippet.")] string? FileName = null,
        [property: Description("video: youtube or vimeo.")] VideoProvider? VideoProvider = null,
        [property: Description("video: video URL.")] string? VideoUrl = null,
        [property: Description("video: accessible title (required).")] string? VideoTitle = null,
        [property: Description("callout: variant (objectives, prereq, steps, tip, idea, note, example, warning, danger, lore, recap).")] string? CalloutVariant = null,
        [property: Description("callout: optional heading.")] string? Heading = null,
        [property: Description("image (exactly 1) / gallery (1-12): images; alt text is required.")] IReadOnlyList<MediaImage>? Images = null,
        [property: Description("compare: before/after images; beforeAlt and afterAlt are required.")] CompareMedia? Compare = null)
    {
        public ContentBlockInput ToInput(int order) => new(
            Id: 0, Order: order, Type: Type, Markdown: Markdown, Code: Code, Language: Language, FileName: FileName,
            VideoProvider: VideoProvider, VideoUrl: VideoUrl, VideoTitle: VideoTitle,
            CalloutVariant: CalloutVariant, Heading: Heading, Images: Images, Compare: Compare);

        public static List<ContentBlockInput>? ToInputs(IReadOnlyList<McpLessonBlock>? blocks) =>
            blocks?.Select((b, i) => b.ToInput(i)).ToList();
    }

    /// <summary>
    /// Rédaction du cursus. Tout contenu créé est un BROUILLON attribué au propriétaire du jeton ; modifier
    /// un contenu déjà publié revient à publier, d'où l'exigence du scope <c>tutorial:publish</c>.
    /// Aucune suppression n'est exposée (action destructive réservée à l'interface).
    /// </summary>
    [McpServerToolType]
    public sealed class TutorialWriteTools(
        IMcpCallerAccessor callers,
        McpResponder responder,
        McpContentReader reader,
        IModuleService modules,
        ILessonService lessons,
        IModuleTransferService transfer)
    {
        private const string PublishedGuard =
            "This content is published: changing it would alter public content. It requires the tutorial:publish scope " +
            "(or set it back to draft first with tutorial_set_*_status).";

        [McpServerTool(Name = "tutorial_create_module", Title = "Create a draft module", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Creates a new tutorial module as a DRAFT owned by the token's administrator. Returns its slug.")]
        [McpScope(McpScopes.TutorialWrite)]
        public async Task<CallToolResult> CreateModule(
            [Description("Title (3-150 characters).")] string title,
            [Description("Short summary (light Markdown, max 500 characters).")] string? summary = null,
            [Description("Language code of the module (e.g. 'fr', 'en'); defaults to 'en'.")] string? language = null)
        {
            McpCaller caller = callers.Caller;
            ServiceResult<string> result = await modules.Create(
                caller.OwnerId, caller.OwnerRole, new CreateModuleRequest(title, summary, language, Publish: false));
            return responder.FromService(result, slug => new { slug, status = ContentStatus.Draft });
        }

        [McpServerTool(Name = "tutorial_update_module", Title = "Update a module", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Updates a module's title, summary or language (changing the language re-aligns all its lessons). " +
                     "Omitted fields are kept. Published modules require tutorial:publish.")]
        [McpScope(McpScopes.TutorialWrite)]
        public async Task<CallToolResult> UpdateModule(
            [Description("Module slug.")] string slug,
            [Description("New title.")] string? title = null,
            [Description("New summary.")] string? summary = null,
            [Description("New language code.")] string? language = null)
        {
            McpCaller caller = callers.Caller;
            ModuleDetail? module = await reader.GetModule(caller, slug);
            if (module == null)
                return responder.NotFound("Module");
            if (module.Status == ContentStatus.Published && !caller.Has(McpScopes.TutorialPublish))
                return responder.Error(PublishedGuard);

            return responder.FromService(await modules.Update(
                caller.OwnerId, caller.OwnerRole, module.Id, new UpdateModuleRequest(title, summary, Status: null, language)));
        }

        [McpServerTool(Name = "tutorial_create_lesson", Title = "Create a draft lesson", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Creates a DRAFT lesson at the end of a module, made of ordered content blocks " +
                     "(read pvzf://docs/lesson-blocks first). The lesson inherits the module language. Returns its slug.")]
        [McpScope(McpScopes.TutorialWrite)]
        public async Task<CallToolResult> CreateLesson(
            [Description("Slug of the module that will contain the lesson.")] string moduleSlug,
            [Description("Title (3-160 characters).")] string title,
            [Description("Ordered content blocks (1-100).")] IReadOnlyList<McpLessonBlock> blocks,
            [Description("Short summary (max 300 characters).")] string? summary = null,
            [Description("Difficulty: 1 (beginner) to 3 (advanced).")] int? difficulty = null)
        {
            McpCaller caller = callers.Caller;
            ModuleDetail? module = await reader.GetModule(caller, moduleSlug);
            if (module == null)
                return responder.NotFound("Module");

            ServiceResult<string> result = await lessons.Create(caller.OwnerId, caller.OwnerRole, module.Id,
                new CreateLessonRequest(title, summary, Publish: false, BodyMarkdown: null,
                    Blocks: McpLessonBlock.ToInputs(blocks), Difficulty: difficulty));
            return responder.FromService(result, slug => new { slug, status = ContentStatus.Draft });
        }

        [McpServerTool(Name = "tutorial_update_lesson", Title = "Update a lesson", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Updates a lesson. Omitted fields are kept; when 'blocks' is given it REPLACES all blocks. The previous " +
                     "state is saved as a version first. Published lessons require tutorial:publish.")]
        [McpScope(McpScopes.TutorialWrite)]
        public async Task<CallToolResult> UpdateLesson(
            [Description("Lesson slug.")] string slug,
            [Description("New title.")] string? title = null,
            [Description("New summary.")] string? summary = null,
            [Description("New difficulty (1-3).")] int? difficulty = null,
            [Description("Full replacement list of ordered blocks.")] IReadOnlyList<McpLessonBlock>? blocks = null)
        {
            McpCaller caller = callers.Caller;
            LessonDetail? lesson = await reader.GetLesson(caller, slug);
            if (lesson == null)
                return responder.NotFound("Lesson");
            if (lesson.Status == ContentStatus.Published && !caller.Has(McpScopes.TutorialPublish))
                return responder.Error(PublishedGuard);

            return responder.FromService(await lessons.Update(caller.OwnerId, caller.OwnerRole, lesson.Id,
                new UpdateLessonRequest(title, summary, BodyMarkdown: null, Status: null,
                    Blocks: McpLessonBlock.ToInputs(blocks), Difficulty: difficulty)));
        }

        [McpServerTool(Name = "tutorial_restore_lesson_version", Title = "Restore a lesson version", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Restores a saved version of a lesson (the current state is saved as a new version first). " +
                     "Published lessons require tutorial:publish.")]
        [McpScope(McpScopes.TutorialWrite)]
        public async Task<CallToolResult> RestoreVersion(
            [Description("Lesson slug.")] string slug,
            [Description("Version number to restore.")] int versionNumber)
        {
            McpCaller caller = callers.Caller;
            LessonDetail? lesson = await reader.GetLesson(caller, slug);
            if (lesson == null)
                return responder.NotFound("Lesson");
            if (lesson.Status == ContentStatus.Published && !caller.Has(McpScopes.TutorialPublish))
                return responder.Error(PublishedGuard);

            return responder.FromService(await lessons.RestoreVersion(caller.OwnerId, caller.OwnerRole, lesson.Id, versionNumber));
        }

        [McpServerTool(Name = "tutorial_duplicate_module", Title = "Duplicate a module (translation)", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Deep-copies a module (lessons, blocks, media files) into a new DRAFT module owned by the token's " +
                     "administrator. This is how a translation starts: pass targetLanguage, then translate the copy's lessons.")]
        [McpScope(McpScopes.TutorialWrite)]
        public async Task<CallToolResult> DuplicateModule(
            [Description("Slug of the module to copy.")] string slug,
            [Description("Language code of the copy (e.g. 'fr'); omit to keep the source language.")] string? targetLanguage = null)
        {
            McpCaller caller = callers.Caller;
            ModuleDetail? source = await reader.GetModule(caller, slug);
            if (source == null)
                return responder.NotFound("Module");

            ServiceResult<string> copy = await transfer.DuplicateModuleAsync(caller.OwnerId, caller.OwnerRole, source.Id);
            if (!copy.Success || copy.Data == null)
                return responder.Error(copy.Message);

            if (!string.IsNullOrWhiteSpace(targetLanguage) && await reader.GetModule(caller, copy.Data) is { } created)
            {
                ServiceResult relabel = await modules.Update(caller.OwnerId, caller.OwnerRole, created.Id,
                    new UpdateModuleRequest(null, null, Status: null, Language: targetLanguage));
                if (!relabel.Success)
                    return responder.Error($"Module copied as '{copy.Data}' but the language change failed: {relabel.Message}");
            }

            return responder.Data(new { slug = copy.Data, status = ContentStatus.Draft });
        }

        [McpServerTool(Name = "tutorial_set_module_status", Title = "Publish / unpublish a module", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Sets a module status: 'published' makes it public, 'draft' hides it again, 'archived' retires it.")]
        [McpScope(McpScopes.TutorialPublish)]
        public async Task<CallToolResult> SetModuleStatus(
            [Description("Module slug.")] string slug,
            [Description("draft, published or archived.")] ContentStatus status)
        {
            McpCaller caller = callers.Caller;
            ModuleDetail? module = await reader.GetModule(caller, slug);
            if (module == null)
                return responder.NotFound("Module");

            return responder.FromService(await modules.Update(caller.OwnerId, caller.OwnerRole, module.Id,
                new UpdateModuleRequest(null, null, status)));
        }

        [McpServerTool(Name = "tutorial_set_lesson_status", Title = "Publish / unpublish a lesson", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Sets a lesson status: 'published' (public once its module is published too), 'draft' or 'archived'.")]
        [McpScope(McpScopes.TutorialPublish)]
        public async Task<CallToolResult> SetLessonStatus(
            [Description("Lesson slug.")] string slug,
            [Description("draft, published or archived.")] ContentStatus status)
        {
            McpCaller caller = callers.Caller;
            LessonDetail? lesson = await reader.GetLesson(caller, slug);
            if (lesson == null)
                return responder.NotFound("Lesson");

            return responder.FromService(await lessons.Update(caller.OwnerId, caller.OwnerRole, lesson.Id,
                new UpdateLessonRequest(null, null, null, status)));
        }
    }
}
