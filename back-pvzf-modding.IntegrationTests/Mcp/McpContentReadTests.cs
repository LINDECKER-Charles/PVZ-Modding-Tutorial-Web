using System.Net;
using System.Text.Json.Nodes;
using BoilerplateJWT.API_Layer.Dtos.Mcp;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Mcp;

/// <summary>Hôte de la classe avec le point d'accès MCP activé.</summary>
public sealed class McpFixture : ApiFixture
{
    protected override IReadOnlyDictionary<string, string?> Settings { get; } =
        new Dictionary<string, string?> { ["Mcp:Enabled"] = "true" };
}

/// <summary>
/// Outils MCP de lecture de contenu (<c>McpContentReader</c>) par HTTP sur Postgres. Un jeton
/// n'existe que pour un ADMIN+ (<c>McpScopes.OwnerCanUseMcp</c>), qui voit par règle tous les
/// brouillons : la frontière se prouve donc sur les listes publiques (jamais de brouillon), sur
/// « mine » (ceux du propriétaire seulement) et sur le rôle COURANT du propriétaire, relu en base
/// à chaque requête (rétrogradé = refusé sur-le-champ). Chaque test a son propriétaire et ses
/// slugs/marqueurs uniques : la base est partagée par la classe.
/// </summary>
public sealed class McpContentReadTests(McpFixture fixture) : IClassFixture<McpFixture>
{
    private static readonly string[] ReadScopes = [McpScopes.TutorialRead, McpScopes.ForumRead];

    [Fact]
    public async Task Admin_token_reads_foreign_drafts_by_rule_and_lists_them_only_on_request()
    {
        (_, McpRpc rpc) = await OwnerAsync();
        (Module draftModule, Lesson draftLesson, Topic draftTopic) = await fixture.WithDbAsync(async db =>
        {
            User modder = await Seed.UserAsync(db, Roles.Moddeur);
            User member = await Seed.UserAsync(db, Roles.User);
            Module module = await Seed.ModuleAsync(db, modder, ContentStatus.Draft);
            Lesson lesson = await Seed.LessonAsync(db, module, modder, ContentStatus.Draft);
            Topic topic = await Seed.TopicAsync(db, member, TopicStatus.Draft);
            return (module, lesson, topic);
        });

        JsonNode module = await rpc.CallToolDataAsync("tutorial_get_module", new { slug = draftModule.Slug });
        Assert.Equal("draft", module["status"]!.GetValue<string>());
        Assert.Contains(module["lessons"]!.AsArray(), l => l!["slug"]!.GetValue<string>() == draftLesson.Slug);

        JsonNode lesson = await rpc.CallToolDataAsync("tutorial_get_lesson", new { slug = draftLesson.Slug });
        Assert.Equal("draft", lesson["status"]!.GetValue<string>());

        JsonNode topic = await rpc.CallToolDataAsync("forum_get_topic", new { slug = draftTopic.Slug });
        Assert.Equal("draft", topic["status"]!.GetValue<string>());

        Assert.Contains(draftModule.Slug, await ModuleSlugsAsync(rpc, includeDrafts: true));
        Assert.DoesNotContain(draftModule.Slug, await ModuleSlugsAsync(rpc, includeDrafts: false));

        (bool isError, string text) = await rpc.CallToolAsync("tutorial_get_module", new { slug = Seed.Unique("absent") });
        Assert.True(isError);
        Assert.Contains("not found", text);
    }

    [Fact]
    public async Task Topic_lists_never_expose_drafts_and_mine_is_bound_to_the_token_owner()
    {
        (User owner, McpRpc rpc) = await OwnerAsync();
        string marker = Seed.Unique("mcpmark").Replace("-", string.Empty);
        (Topic published, Topic ownDraft) = await fixture.WithDbAsync(async db =>
        {
            User member = await Seed.UserAsync(db, Roles.User);
            Topic pub = await Seed.TopicAsync(db, member, TopicStatus.Published, title: $"{marker.ToUpperInvariant()} public");
            await Seed.TopicAsync(db, member, TopicStatus.Draft, title: $"{marker} brouillon d'un membre");
            Topic mine = await Seed.TopicAsync(db, owner, TopicStatus.Draft, title: $"{marker} brouillon du propriétaire");
            return (pub, mine);
        });

        JsonNode search = await rpc.CallToolDataAsync("forum_list_topics", new { search = marker });
        Assert.Equal(1, search["total"]!.GetValue<int>());
        Assert.Equal([published.Slug], Slugs(search));

        JsonNode mine = await rpc.CallToolDataAsync("forum_list_topics", new { mine = true, status = "draft" });
        Assert.Equal([ownDraft.Slug], Slugs(mine));
    }

    [Fact]
    public async Task Tutorial_search_matches_published_lessons_case_insensitively_only()
    {
        (_, McpRpc rpc) = await OwnerAsync();
        string marker = Seed.Unique("graine").Replace("-", string.Empty);
        Lesson published = await fixture.WithDbAsync(async db =>
        {
            User modder = await Seed.UserAsync(db, Roles.Moddeur);
            Module module = await Seed.ModuleAsync(db, modder, ContentStatus.Published);
            Lesson lesson = await Seed.LessonAsync(db, module, modder, ContentStatus.Published, title: $"Les {marker.ToUpperInvariant()}");
            await Seed.LessonAsync(db, module, modder, ContentStatus.Draft, title: $"{marker} en brouillon");
            return lesson;
        });

        JsonNode result = await rpc.CallToolDataAsync("tutorial_search", new { query = marker });

        JsonNode only = Assert.Single(result["lessons"]!.AsArray())!;
        Assert.Equal(published.Slug, only["slug"]!.GetValue<string>());
    }

    [Fact]
    public async Task Token_is_capped_by_the_owner_current_role_reread_on_every_request()
    {
        (User owner, McpRpc rpc) = await OwnerAsync();
        Assert.Equal(HttpStatusCode.OK, (await rpc.SendAsync("tools/list")).StatusCode);

        await fixture.WithDbAsync(db => db.Users.Where(u => u.Id == owner.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, Roles.Moddeur)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await rpc.SendAsync("tools/list")).StatusCode);
    }

    // --------------------------------------------------------------------------------------

    private async Task<(User Owner, McpRpc Rpc)> OwnerAsync()
    {
        User owner = await fixture.WithDbAsync(db => Seed.UserAsync(db, Roles.Admin));
        using IServiceScope scope = fixture.Factory.Services.CreateScope();
        var created = await scope.ServiceProvider.GetRequiredService<IMcpTokenService>()
            .CreateAsync(owner.Id, owner.Role, new CreateMcpTokenRequest("integration", ReadScopes, 7));
        Assert.True(created.Success, created.Message);
        return (owner, new McpRpc(fixture.Factory.CreateClient(), created.Data!.Secret));
    }

    private static async Task<List<string>> ModuleSlugsAsync(McpRpc rpc, bool includeDrafts)
    {
        JsonNode page = await rpc.CallToolDataAsync("tutorial_list_modules", new { includeDrafts, limit = 100 });
        Assert.True(page["total"]!.GetValue<int>() <= 100, "Page tronquée : la base de la classe a grossi.");
        return Slugs(page);
    }

    private static List<string> Slugs(JsonNode page) =>
        page["items"]!.AsArray().Select(i => i!["slug"]!.GetValue<string>()).ToList();
}
