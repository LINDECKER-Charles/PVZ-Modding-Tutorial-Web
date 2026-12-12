using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Authorization;

/// <summary>
/// Règle unique des brouillons (<see cref="ContentVisibility"/>) traduite par Npgsql à travers les
/// vrais services : prédicats appliqués en SQL, héritage module → mini-cours (jointure dans un
/// sous-compte corrélé), compteurs de mini-cours par appelant. Seuls l'auteur et l'ADMIN+ voient
/// un contenu non publié ; pour les autres il est introuvable.
/// </summary>
public sealed class DraftVisibilityTests : DatabaseTest
{
    public static TheoryData<string, bool> Viewers => new()
    {
        { "anonymous", false },
        { "user", false },
        { "other-moddeur", false },
        { "author", true },
        { "admin", true },
    };

    private AppServices Services => new(Db);

    // ------------------------------- Tutoriel -------------------------------

    [Theory]
    [MemberData(nameof(Viewers))]
    public async Task Curriculum_lists_and_counts_drafts_only_for_author_and_admin(string viewerKey, bool canSee)
    {
        World w = await SeedAsync();
        ContentViewer viewer = w.Viewer(viewerKey);

        IReadOnlyList<ModuleListItem> withDrafts = await Services.Modules.ListCurriculum(
            new TutorialQuery(AllLanguages: true, IncludeDrafts: true), viewer);

        Assert.Equal(canSee, withDrafts.Any(m => m.Slug == w.DraftModule.Slug));
        Assert.Equal(canSee ? 2 : 1, withDrafts.Single(m => m.Slug == w.PublishedModule.Slug).LessonCount);
        if (canSee)
            Assert.Equal(1, withDrafts.Single(m => m.Slug == w.DraftModule.Slug).LessonCount);

        // Sans IncludeDrafts : vue publique, quel que soit l'appelant.
        ModuleListItem only = Assert.Single(await Services.Modules.ListCurriculum(
            new TutorialQuery(AllLanguages: true), viewer));
        Assert.Equal(w.PublishedModule.Slug, only.Slug);
        Assert.Equal(1, only.LessonCount);
    }

    [Theory]
    [MemberData(nameof(Viewers))]
    public async Task Module_and_lesson_detail_hide_drafts_from_third_parties(string viewerKey, bool canSee)
    {
        World w = await SeedAsync();
        ContentViewer viewer = w.Viewer(viewerKey);

        Assert.Equal(canSee, await Services.Modules.GetBySlug(w.DraftModule.Slug, viewer, includeDrafts: true) != null);
        Assert.Equal(canSee, await Services.Modules.GetBySlug(w.DraftModule.Slug, viewer, includeDrafts: false) != null);
        Assert.Equal(canSee, await Services.Lessons.GetBySlug(w.DraftLesson.Slug, viewer, includeDrafts: true) != null);
        // Mini-cours publié d'un module brouillon : hérite de l'invisibilité du module.
        Assert.Equal(canSee, await Services.Lessons.GetBySlug(w.LessonInDraftModule.Slug, viewer, includeDrafts: true) != null);

        ModuleDetail published = (await Services.Modules.GetBySlug(w.PublishedModule.Slug, viewer, includeDrafts: true))!;
        Assert.Equal(canSee, published.Lessons.Any(l => l.Slug == w.DraftLesson.Slug));

        LessonDetail lesson = (await Services.Lessons.GetBySlug(w.PublicLesson.Slug, viewer, includeDrafts: true))!;
        Assert.Equal(canSee ? w.DraftLesson.Slug : null, lesson.Next?.Slug);
    }

    [Fact]
    public async Task Lesson_inherits_module_rule_even_when_its_author_differs()
    {
        World w = await SeedAsync();
        // Brouillon rédigé par un autre modder dans le module publié de l'auteur.
        Lesson foreignDraft = await Seed.LessonAsync(Db, w.PublishedModule, w.Other, ContentStatus.Draft, order: 2);

        async Task<int> CountFor(ContentViewer viewer) =>
            (await Services.Modules.ListCurriculum(new TutorialQuery(AllLanguages: true, IncludeDrafts: true), viewer))
            .Single(m => m.Slug == w.PublishedModule.Slug).LessonCount;

        Assert.Equal(2, await CountFor(w.Viewer("author")));          // public + son brouillon
        Assert.Equal(2, await CountFor(w.Viewer("other-moddeur")));   // public + son brouillon
        Assert.Equal(3, await CountFor(w.Viewer("admin")));

        Assert.Null(await Services.Lessons.GetBySlug(foreignDraft.Slug, w.Viewer("author"), includeDrafts: true));
        Assert.NotNull(await Services.Lessons.GetBySlug(foreignDraft.Slug, w.Viewer("other-moddeur"), includeDrafts: true));

        ModuleListItem profile = Assert.Single(await Services.Modules.ListByAuthor(w.Author.Slug));
        Assert.Equal(w.PublishedModule.Slug, profile.Slug);
        Assert.Equal(1, profile.LessonCount); // profil public : aucun brouillon compté
    }

    // ------------------------------- Forum -------------------------------

    [Theory]
    [MemberData(nameof(Viewers))]
    public async Task Topic_draft_detail_only_for_author_and_admin_and_never_in_public_list(string viewerKey, bool canSee)
    {
        World w = await SeedAsync();
        ContentViewer viewer = w.Viewer(viewerKey);

        Assert.Equal(canSee, await Services.TopicQuery.GetBySlug(w.DraftTopic.Slug, viewer.UserId, viewer.Role) != null);

        // Liste publique : règle d'un anonyme pour tout le monde, auteur et ADMIN compris.
        PagedResult<TopicListItem> page = await Services.Topics.List(new TopicQuery(AllLanguages: true), viewer.UserId);
        Assert.Equal(1, page.Total);
        Assert.Equal(w.PublishedTopic.Slug, Assert.Single(page.Items).Slug);

        if (viewer.UserId is int userId)
        {
            PagedResult<TopicListItem> mine = await Services.Topics.List(
                new TopicQuery(Mine: true, Status: TopicStatus.Draft, AllLanguages: true), userId);
            Assert.Equal(viewerKey == "author", mine.Items.Any(i => i.Slug == w.DraftTopic.Slug));
            Assert.All(mine.Items, i => Assert.Equal(TopicStatus.Draft, i.Status));
        }
    }

    [Fact]
    public async Task Every_topic_sort_translates_and_keeps_drafts_out()
    {
        World w = await SeedAsync();
        await Seed.CommentAsync(Db, w.PublishedTopic, w.Member);

        foreach (TopicSort sort in Enum.GetValues<TopicSort>())
        {
            PagedResult<TopicListItem> page = await Services.Topics.List(
                new TopicQuery(Sort: sort, AllLanguages: true), w.Admin.Id);

            Assert.DoesNotContain(page.Items, i => i.Slug == w.DraftTopic.Slug);
            if (sort != TopicSort.Unanswered)
                Assert.Equal(w.PublishedTopic.Slug, Assert.Single(page.Items).Slug);
            else
                Assert.Empty(page.Items); // le seul sujet publié a une réponse
        }
    }

    [Fact]
    public async Task Reaction_on_own_draft_bumps_activity_through_ExecuteUpdate_and_stays_NotFound_for_others()
    {
        World w = await SeedAsync();
        ToggleReactionRequest heart = new(ReactionTarget.Topic, w.DraftTopic.Id, ReactionType.Heart);

        ServiceResult thirdParty = await Services.Reactions.Toggle(w.Other.Id, Roles.Moddeur, heart);
        ServiceResult author = await Services.Reactions.Toggle(w.Author.Id, Roles.Moddeur, heart);

        Assert.Equal(ServiceErrorKind.NotFound, thirdParty.ErrorKind);
        Assert.True(author.Success, author.Message);

        await using var read = NewContext();
        Topic topic = await read.Topics.Include(t => t.Reactions).SingleAsync(t => t.Id == w.DraftTopic.Id);
        Assert.Equal(w.Author.Id, Assert.Single(topic.Reactions).UserId);
        Assert.True(topic.LastActivityAt > Seed.Epoch, "ExecuteUpdate n'a pas rafraîchi LastActivityAt.");
        Assert.Equal(DateTimeKind.Utc, topic.LastActivityAt.Kind);
    }

    // ------------------------------- Amorçage -------------------------------

    /// <summary>
    /// Module publié (mini-cours publié puis brouillon), module brouillon (mini-cours publié), sujet
    /// publié et sujet brouillon : tout est rédigé par l'auteur MODDEUR.
    /// </summary>
    private async Task<World> SeedAsync()
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);
        User other = await Seed.UserAsync(Db, Roles.Moddeur);
        User member = await Seed.UserAsync(Db, Roles.User);
        User admin = await Seed.UserAsync(Db, Roles.Admin);

        Module published = await Seed.ModuleAsync(Db, author, ContentStatus.Published, order: 0);
        Lesson publicLesson = await Seed.LessonAsync(Db, published, author, ContentStatus.Published, order: 0);
        Lesson draftLesson = await Seed.LessonAsync(Db, published, author, ContentStatus.Draft, order: 1);

        Module draftModule = await Seed.ModuleAsync(Db, author, ContentStatus.Draft, order: 1);
        Lesson inDraftModule = await Seed.LessonAsync(Db, draftModule, author, ContentStatus.Published);

        Topic publishedTopic = await Seed.TopicAsync(Db, author, TopicStatus.Published, createdAt: Seed.Epoch);
        Topic draftTopic = await Seed.TopicAsync(Db, author, TopicStatus.Draft, createdAt: Seed.Epoch);

        return new World(author, other, member, admin, published, publicLesson, draftLesson,
            draftModule, inDraftModule, publishedTopic, draftTopic);
    }

    private sealed record World(
        User Author, User Other, User Member, User Admin,
        Module PublishedModule, Lesson PublicLesson, Lesson DraftLesson,
        Module DraftModule, Lesson LessonInDraftModule,
        Topic PublishedTopic, Topic DraftTopic)
    {
        public ContentViewer Viewer(string key) => key switch
        {
            "anonymous" => ContentViewer.Anonymous,
            "user" => ContentViewer.Of(Member.Id, Member.Role),
            "other-moddeur" => ContentViewer.Of(Other.Id, Other.Role),
            "author" => ContentViewer.Of(Author.Id, Author.Role),
            "admin" => ContentViewer.Of(Admin.Id, Admin.Role),
            _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
        };
    }
}
