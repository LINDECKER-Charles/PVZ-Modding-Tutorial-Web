using System.Net;
using System.Text.Json.Nodes;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Http;

/// <summary>
/// Parcours d'autorisation critiques par le VRAI pipeline HTTP (JwtBearer lu dans le cookie de
/// session, [Authorize(Roles)], contrôleurs, services, Postgres). Contrats affirmés tels que codés :
/// <list type="bullet">
/// <item>lecture d'un brouillon : 404 pour qui ne peut pas le voir (lecture [AllowAnonymous]),
/// jamais 401/403 — l'existence du brouillon n'est pas révélée ;</item>
/// <item>/api/admin/* : 401 sans session, 403 sous ADMIN (AdminPolicy = ADMIN + SUPER_ADMIN) ;</item>
/// <item>/api/admin/backups : SUPER_ADMIN seul, 403 pour un ADMIN.</item>
/// </list>
/// Les 200 des endpoints admin prouvent aussi que leurs requêtes se traduisent sur Npgsql (une
/// requête intraduisible ressort en 400 via GlobalExceptionHandler).
/// </summary>
public sealed class AuthorizationHttpTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    public static TheoryData<string, bool> DraftReaders => new()
    {
        { "anonymous", false },
        { Roles.User, false },
        { "other-moddeur", false },
        { "author", true },
        { Roles.Admin, true },
    };

    [Theory]
    [MemberData(nameof(DraftReaders))]
    public async Task Draft_module_lesson_and_topic_are_404_unless_author_or_admin(string reader, bool canSee)
    {
        Drafts drafts = await fixture.WithDbAsync(async db =>
        {
            User author = await Seed.UserAsync(db, Roles.Moddeur);
            Module published = await Seed.ModuleAsync(db, author, ContentStatus.Published);
            Module draftModule = await Seed.ModuleAsync(db, author, ContentStatus.Draft);
            Lesson draftLesson = await Seed.LessonAsync(db, published, author, ContentStatus.Draft);
            Topic draftTopic = await Seed.TopicAsync(db, author, TopicStatus.Draft);
            User? viewer = reader switch
            {
                "anonymous" => null,
                "author" => author,
                "other-moddeur" => await Seed.UserAsync(db, Roles.Moddeur),
                _ => await Seed.UserAsync(db, reader),
            };
            return new Drafts(viewer, published, draftModule, draftLesson, draftTopic);
        });
        using HttpClient client = fixture.Factory.ClientFor(drafts.Viewer);
        HttpStatusCode expected = canSee ? HttpStatusCode.OK : HttpStatusCode.NotFound;

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/tutorial/modules/{drafts.Published.Slug}")).StatusCode);
        Assert.Equal(expected, (await client.GetAsync($"/api/tutorial/modules/{drafts.DraftModule.Slug}")).StatusCode);
        Assert.Equal(expected, (await client.GetAsync($"/api/tutorial/lessons/{drafts.DraftLesson.Slug}?includeDrafts=true")).StatusCode);
        Assert.Equal(expected, (await client.GetAsync($"/api/topics/{drafts.DraftTopic.Slug}")).StatusCode);

        string curriculum = await client.GetStringAsync("/api/tutorial/modules?allLanguages=true&includeDrafts=true");
        Assert.Equal(canSee, curriculum.Contains(drafts.DraftModule.Slug, StringComparison.Ordinal));
    }

    public static TheoryData<string?, HttpStatusCode> AdminCallers => new()
    {
        { null, HttpStatusCode.Unauthorized },
        { Roles.User, HttpStatusCode.Forbidden },
        { Roles.Moddeur, HttpStatusCode.Forbidden },
        { Roles.Moderateur, HttpStatusCode.Forbidden },
        { Roles.Admin, HttpStatusCode.OK },
        { Roles.SuperAdmin, HttpStatusCode.OK },
    };

    [Theory]
    [MemberData(nameof(AdminCallers))]
    public async Task Admin_endpoints_require_admin_and_run_on_postgres(string? role, HttpStatusCode expected)
    {
        (User? caller, User target) = await fixture.WithDbAsync(async db =>
        {
            User target = await Seed.UserAsync(db, Roles.User);
            Topic topic = await Seed.TopicAsync(db, target, TopicStatus.Published);
            await Seed.CommentAsync(db, topic, target);
            User? caller = role is null ? null : await Seed.UserAsync(db, role);
            return (caller, target);
        });
        using HttpClient client = fixture.Factory.ClientFor(caller);

        string[] endpoints =
        [
            "/api/admin?limit=5&search=it.local",
            $"/api/admin/users/{target.Id}/content?page=1&pageSize=5",
            "/api/admin/moderation",
            "/api/admin/stats/overview",
            "/api/admin/stats/signups?days=30",
            "/api/admin/stats/content?days=14",
            "/api/admin/stats/reports?days=14",
            "/api/admin/stats/distributions",
        ];
        foreach (string endpoint in endpoints)
        {
            HttpResponseMessage response = await client.GetAsync(endpoint);
            Assert.True(expected == response.StatusCode,
                $"{endpoint} -> {(int)response.StatusCode} (attendu {(int)expected}) : {await response.Content.ReadAsStringAsync()}");
        }
    }

    [Fact]
    public async Task Admin_user_content_is_404_for_an_unknown_user_and_paginates_a_known_one()
    {
        (User admin, User target) = await fixture.WithDbAsync(async db =>
        {
            User target = await Seed.UserAsync(db, Roles.User);
            Topic topic = await Seed.TopicAsync(db, target, TopicStatus.Published, createdAt: Seed.Epoch);
            await Seed.CommentAsync(db, topic, target, createdAt: Seed.Epoch.AddHours(1));
            await Seed.CommentAsync(db, topic, target, createdAt: Seed.Epoch.AddHours(2));
            return (await Seed.UserAsync(db, Roles.Admin), target);
        });
        using HttpClient client = fixture.Factory.ClientFor(admin);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/admin/users/2147483647/content")).StatusCode);

        JsonNode page = JsonNode.Parse(await client.GetStringAsync($"/api/admin/users/{target.Id}/content?page=2&pageSize=2"))!;
        Assert.Equal(3, page["total"]!.GetValue<int>());
        JsonNode last = Assert.Single(page["items"]!.AsArray())!;
        Assert.Equal("topic", last["type"]!.GetValue<string>());
    }

    public static TheoryData<string?, HttpStatusCode> BackupCallers => new()
    {
        { null, HttpStatusCode.Unauthorized },
        { Roles.Admin, HttpStatusCode.Forbidden },
        { Roles.SuperAdmin, HttpStatusCode.OK },
    };

    [Theory]
    [MemberData(nameof(BackupCallers))]
    public async Task Backup_status_is_reserved_to_super_admin(string? role, HttpStatusCode expected)
    {
        User? caller = role is null ? null : await fixture.WithDbAsync(db => Seed.UserAsync(db, role));
        using HttpClient client = fixture.Factory.ClientFor(caller);

        HttpResponseMessage response = await client.GetAsync("/api/admin/backups");

        Assert.True(expected == response.StatusCode,
            $"/api/admin/backups -> {(int)response.StatusCode} : {await response.Content.ReadAsStringAsync()}");
    }

    private sealed record Drafts(User? Viewer, Module Published, Module DraftModule, Lesson DraftLesson, Topic DraftTopic);
}
