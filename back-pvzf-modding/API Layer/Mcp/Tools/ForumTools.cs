using System.ComponentModel;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp.Tools
{
    /// <summary>
    /// Forum : lecture des sujets et commentaires, rédaction de sujets en brouillon, traductions,
    /// publication (scope dédié). Les vues ne sont jamais incrémentées par l'IA.
    /// </summary>
    [McpServerToolType]
    public sealed class ForumTools(
        IMcpCallerAccessor callers,
        McpResponder responder,
        McpContentReader reader,
        ITopicService topics,
        ICommentService comments,
        ICategoryService categories)
    {
        private const string PublishedGuard =
            "This topic is published: changing it would alter public content. It requires the forum:publish scope.";

        [McpServerTool(Name = "forum_list_topics", Title = "List forum topics", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Lists forum topics with filters and sorting. Paginated (total included).")]
        [McpScope(McpScopes.ForumRead)]
        public async Task<CallToolResult> ListTopics(
            [Description("Free-text search in titles and bodies.")] string? search = null,
            [Description("tutorial or question.")] TopicType? type = null,
            [Description("Category slug.")] string? category = null,
            [Description("Tag.")] string? tag = null,
            [Description("draft, published or archived (drafts are visible to their author and administrators only).")] TopicStatus? status = null,
            [Description("Only topics written by the token's administrator.")] bool mine = false,
            [Description("Language code; omit for every language.")] string? language = null,
            [Description("recent, popular, most_commented, hot, top or unanswered.")] TopicSort sort = TopicSort.Recent,
            [Description("Page size, 1-50 (default 20).")] int limit = 20,
            [Description("Number of items to skip.")] int offset = 0)
        {
            (int l, int o) = McpPaging.Clamp(limit, offset, 50);
            TopicQuery query = new(
                Limit: l, Offset: o, Type: type, Category: category, Tag: tag, Search: search, Author: null,
                Sort: sort, Mine: mine, Status: status, Language: language,
                AllLanguages: string.IsNullOrWhiteSpace(language));

            return responder.Data(await reader.ListTopics(callers.Caller, query));
        }

        [McpServerTool(Name = "forum_get_topic", Title = "Get a forum topic", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Returns a topic (by slug) with its Markdown body, code snippets, tags, translations and status.")]
        [McpScope(McpScopes.ForumRead)]
        public async Task<CallToolResult> GetTopic([Description("Topic slug.")] string slug)
        {
            TopicDetail? topic = await reader.GetTopic(callers.Caller, slug);
            return topic == null ? responder.NotFound("Topic") : responder.Data(topic);
        }

        [McpServerTool(Name = "forum_list_comments", Title = "List topic comments", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Lists the comment threads of a topic (root comments paginated, replies nested).")]
        [McpScope(McpScopes.ForumRead)]
        public async Task<CallToolResult> ListComments(
            [Description("Topic slug.")] string topicSlug,
            [Description("top or newest.")] CommentSort sort = CommentSort.Top,
            [Description("Page size, 1-50 (default 20).")] int limit = 20,
            [Description("Number of root comments to skip.")] int offset = 0)
        {
            McpCaller caller = callers.Caller;
            TopicDetail? topic = await reader.GetTopic(caller, topicSlug);
            if (topic == null)
                return responder.NotFound("Topic");

            (int l, int o) = McpPaging.Clamp(limit, offset, 50);
            PagedResult<CommentDto>? page = await comments.ListForTopic(topic.Id, caller.OwnerId, caller.OwnerRole, l, o, sort);
            return page == null ? responder.NotFound("Topic") : responder.Data(page);
        }

        [McpServerTool(Name = "forum_list_categories", Title = "List forum categories and tags", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Lists forum categories (id, slug, name) and existing tags, to fill forum_create_topic.")]
        [McpScope(McpScopes.ForumRead)]
        public async Task<CallToolResult> ListCategories() =>
            responder.Data(new { categories = await categories.List(), tags = await categories.ListTags() });

        [McpServerTool(Name = "forum_create_topic", Title = "Create a draft topic", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Creates a forum topic as a DRAFT authored by the token's administrator. Returns its slug.")]
        [McpScope(McpScopes.ForumWrite)]
        public async Task<CallToolResult> CreateTopic(
            [Description("Title.")] string title,
            [Description("tutorial or question.")] TopicType type,
            [Description("Markdown body (see pvzf://docs/markdown).")] string bodyMarkdown,
            [Description("Optional short excerpt.")] string? excerpt = null,
            [Description("Category id (see forum_list_categories).")] int? categoryId = null,
            [Description("Tags.")] IReadOnlyList<string>? tags = null,
            [Description("Code snippets attached to the topic.")] IReadOnlyList<CodeSnippetInput>? snippets = null,
            [Description("Language code; defaults to the administrator's preferred language.")] string? language = null)
        {
            McpCaller caller = callers.Caller;
            ServiceResult<string> result = await topics.Create(caller.OwnerId, caller.OwnerRole, new CreateTopicRequest(
                title, type, bodyMarkdown, excerpt, categoryId, tags, snippets, Publish: false, language));
            return responder.FromService(result, slug => new { slug, status = TopicStatus.Draft });
        }

        [McpServerTool(Name = "forum_update_topic", Title = "Update a topic", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Updates a topic authored by the administrator (omitted fields are kept; snippets/tags replace the " +
                     "existing ones when given). Published topics require forum:publish.")]
        [McpScope(McpScopes.ForumWrite)]
        public async Task<CallToolResult> UpdateTopic(
            [Description("Topic slug.")] string slug,
            [Description("New title.")] string? title = null,
            [Description("New Markdown body.")] string? bodyMarkdown = null,
            [Description("New excerpt.")] string? excerpt = null,
            [Description("New category id.")] int? categoryId = null,
            [Description("Replacement tags.")] IReadOnlyList<string>? tags = null,
            [Description("Replacement code snippets.")] IReadOnlyList<CodeSnippetInput>? snippets = null,
            [Description("New language code.")] string? language = null)
        {
            McpCaller caller = callers.Caller;
            TopicDetail? topic = await reader.GetTopic(caller, slug);
            if (topic == null)
                return responder.NotFound("Topic");
            if (topic.Status == TopicStatus.Published && !caller.Has(McpScopes.ForumPublish))
                return responder.Error(PublishedGuard);

            return responder.FromService(await topics.Update(caller.OwnerId, caller.OwnerRole, topic.Id,
                new UpdateTopicRequest(title, bodyMarkdown, excerpt, categoryId, tags, snippets, language)));
        }

        [McpServerTool(Name = "forum_link_translation", Title = "Link topic translations", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Declares two topics written in different languages as translations of each other.")]
        [McpScope(McpScopes.ForumWrite)]
        public async Task<CallToolResult> LinkTranslation(
            [Description("Slug of the topic to attach.")] string slug,
            [Description("Slug of a topic of the translation group to join.")] string targetSlug)
        {
            McpCaller caller = callers.Caller;
            TopicDetail? topic = await reader.GetTopic(caller, slug);
            if (topic == null)
                return responder.NotFound("Topic");

            return responder.FromService(await topics.LinkTranslation(caller.OwnerId, caller.OwnerRole, topic.Id, targetSlug));
        }

        [McpServerTool(Name = "forum_publish_topic", Title = "Publish a topic", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Publishes a draft topic authored by the token's administrator, making it public.")]
        [McpScope(McpScopes.ForumPublish)]
        public async Task<CallToolResult> PublishTopic([Description("Topic slug.")] string slug)
        {
            McpCaller caller = callers.Caller;
            TopicDetail? topic = await reader.GetTopic(caller, slug);
            if (topic == null)
                return responder.NotFound("Topic");

            return responder.FromService(await topics.Publish(caller.OwnerId, topic.Id));
        }
    }
}
