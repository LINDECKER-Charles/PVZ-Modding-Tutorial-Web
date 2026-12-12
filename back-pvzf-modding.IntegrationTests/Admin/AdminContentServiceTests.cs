using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Admin;

/// <summary>
/// Flux admin d'un utilisateur (topics + commentaires) : la requête qui a cassé en production
/// (set-operation non traduisible, 400 trompeur). Vérifie qu'elle s'exécute sur Postgres
/// (Substring en projection, deux requêtes bornées) et que la fusion pagine sans trou ni doublon
/// à travers les deux sources entrelacées.
/// </summary>
public sealed class AdminContentServiceTests : DatabaseTest
{
    private const int ExcerptLength = 280;

    private AdminContentService Service => new AppServices(NewContext()).AdminContent;

    [Fact]
    public async Task User_content_runs_on_postgres_and_pages_through_both_sources_without_gap_or_duplicate()
    {
        Feed feed = await SeedFeedAsync();

        List<AdminUserContentItem> concatenated = [];
        for (int page = 1; page <= 3; page++)
        {
            PagedResult<AdminUserContentItem> result = await Service.GetUserContent(feed.User.Id, page, pageSize: 3);
            Assert.Equal(7, result.Total);
            Assert.Equal(3, result.Limit);
            Assert.Equal((page - 1) * 3, result.Offset);
            concatenated.AddRange(result.Items);
        }

        Assert.Equal(feed.NewestFirst, concatenated.Select(i => (i.Type, i.Id)));
        Assert.Empty((await Service.GetUserContent(feed.User.Id, page: 4, pageSize: 3)).Items);
    }

    [Fact]
    public async Task User_content_projects_bounded_excerpts_parent_slugs_and_soft_deleted_rows()
    {
        Feed feed = await SeedFeedAsync();

        PagedResult<AdminUserContentItem> all = await Service.GetUserContent(feed.User.Id, page: 0, pageSize: 0);

        Assert.Equal(20, all.Limit); // valeurs par défaut
        Assert.Equal(feed.NewestFirst, all.Items.Select(i => (i.Type, i.Id)));
        Assert.All(all.Items, i => Assert.Equal(DateTimeKind.Utc, i.CreatedAt.Kind));

        AdminUserContentItem longTopic = Item(all, "topic", feed.LongTopic.Id);
        Assert.Equal(feed.LongTopic.Title, longTopic.Title);
        Assert.Equal(feed.LongTopic.BodyMarkdown[..ExcerptLength], longTopic.Excerpt);
        Assert.Equal(feed.LongTopic.Slug, longTopic.TopicSlug);

        Assert.Equal("Résumé explicite", Item(all, "topic", feed.ExcerptTopic.Id).Excerpt);
        Assert.True(Item(all, "topic", feed.DeletedTopic.Id).IsDeleted);

        AdminUserContentItem longComment = Item(all, "comment", feed.LongComment.Id);
        Assert.Null(longComment.Title);
        Assert.Equal(feed.LongComment.BodyMarkdown[..ExcerptLength], longComment.Excerpt);
        Assert.Equal(feed.ForeignTopic.Slug, longComment.TopicSlug); // sujet parent d'un autre auteur
        Assert.True(Item(all, "comment", feed.DeletedComment.Id).IsDeleted);
    }

    [Fact]
    public async Task Moderation_dashboard_splits_team_drafts_from_those_needing_review()
    {
        User admin = await Seed.UserAsync(Db, Roles.Admin);
        User modder = await Seed.UserAsync(Db, Roles.Moddeur);
        Module module = await Seed.ModuleAsync(Db, modder, ContentStatus.Published);
        Lesson foreignLesson = await Seed.LessonAsync(Db, module, modder, ContentStatus.Draft);
        Lesson ownLesson = await Seed.LessonAsync(Db, module, admin, ContentStatus.Draft);
        await Seed.LessonAsync(Db, module, modder, ContentStatus.Published);
        Topic foreignTopic = await Seed.TopicAsync(Db, modder, TopicStatus.Draft);
        await Seed.TagAsync(Db, "wip", foreignTopic);
        await Seed.TopicAsync(Db, modder, TopicStatus.Draft, isDeleted: true);
        await Seed.TopicAsync(Db, modder, TopicStatus.Published);

        AdminModerationDashboard dashboard = await Service.GetModerationDashboard(admin.Id);

        Assert.Equal(foreignLesson.Id, Assert.Single(dashboard.NeedsReview.Lessons).Id);
        Assert.Equal(
            new[] { foreignLesson.Id, ownLesson.Id }.Order(),
            dashboard.TeamDrafts.Lessons.Select(l => l.Id).Order());
        var topic = Assert.Single(dashboard.TeamDrafts.Topics);
        Assert.Equal(foreignTopic.Id, topic.Id);
        Assert.Equal(["wip"], topic.Tags);
        Assert.Equal(foreignTopic.Id, Assert.Single(dashboard.NeedsReview.Topics).Id);
    }

    private static AdminUserContentItem Item(PagedResult<AdminUserContentItem> page, string type, int id) =>
        Assert.Single(page.Items, i => i.Type == type && i.Id == id);

    /// <summary>
    /// 3 sujets + 4 commentaires de l'utilisateur, dates distinctes et entrelacées (t0…t6), plus le
    /// contenu d'un autre auteur qui ne doit jamais apparaître.
    /// </summary>
    private async Task<Feed> SeedFeedAsync()
    {
        User user = await Seed.UserAsync(Db, Roles.User);
        User other = await Seed.UserAsync(Db, Roles.User);
        DateTime t = Seed.Epoch;

        Topic foreign = await Seed.TopicAsync(Db, other, TopicStatus.Published, createdAt: t.AddDays(-1));
        await Seed.CommentAsync(Db, foreign, other, createdAt: t.AddDays(3));

        Topic longTopic = await Seed.TopicAsync(Db, user, TopicStatus.Published,
            body: new string('a', ExcerptLength) + "-au-delà-de-la-borne", createdAt: t);
        Comment c1 = await Seed.CommentAsync(Db, foreign, user, "Premier commentaire", createdAt: t.AddHours(1));
        Topic excerptTopic = await Seed.TopicAsync(Db, user, TopicStatus.Draft,
            excerpt: "Résumé explicite", createdAt: t.AddHours(2));
        Comment longComment = await Seed.CommentAsync(Db, foreign, user,
            new string('c', ExcerptLength + 40), createdAt: t.AddHours(3));
        Comment deletedComment = await Seed.CommentAsync(Db, longTopic, user, "Supprimé", createdAt: t.AddHours(4), isDeleted: true);
        Topic deletedTopic = await Seed.TopicAsync(Db, user, TopicStatus.Published, createdAt: t.AddHours(5), isDeleted: true);
        Comment c4 = await Seed.CommentAsync(Db, longTopic, user, "Dernier", createdAt: t.AddHours(6));

        (string, int)[] newestFirst =
        [
            ("comment", c4.Id), ("topic", deletedTopic.Id), ("comment", deletedComment.Id),
            ("comment", longComment.Id), ("topic", excerptTopic.Id), ("comment", c1.Id), ("topic", longTopic.Id),
        ];
        return new Feed(user, foreign, longTopic, excerptTopic, deletedTopic, longComment, deletedComment, newestFirst);
    }

    private sealed record Feed(
        User User, Topic ForeignTopic, Topic LongTopic, Topic ExcerptTopic, Topic DeletedTopic,
        Comment LongComment, Comment DeletedComment, (string Type, int Id)[] NewestFirst);
}
