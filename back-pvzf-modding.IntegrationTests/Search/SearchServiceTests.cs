using BoilerplateJWT.API_Layer.Dtos.Search;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Search;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Search;

/// <summary>
/// Recherche unifiée sur Postgres : <c>EF.Functions.ILike</c> (intraduisible en InMemory, d'où
/// des tests unitaires limités au terme vide), filtre de langue via la navigation module, tags
/// populaires (GroupBy / Count / OrderBy / Take traduits) et exclusion de tout non-publié.
/// </summary>
public sealed class SearchServiceTests : DatabaseTest
{
    private SearchService Search => new AppServices(NewContext()).Search;

    [Theory]
    [InlineData("plante")]
    [InlineData("  PLANTE ")]
    [InlineData("PlAnTe")]
    public async Task Lessons_match_title_or_summary_case_insensitively_published_only(string query)
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);
        Module en = await Seed.ModuleAsync(Db, author, ContentStatus.Published, "en", order: 0);
        Lesson byTitle = await Seed.LessonAsync(Db, en, author, ContentStatus.Published, title: "Créer une PLANTE de feu", order: 0);
        Lesson bySummary = await Seed.LessonAsync(Db, en, author, ContentStatus.Published,
            title: "Feuilles de style", summary: "Guide des Plantes rares", order: 1);
        await Seed.LessonAsync(Db, en, author, ContentStatus.Draft, title: "plante en brouillon", order: 2);
        await Seed.LessonAsync(Db, en, author, ContentStatus.Published, title: "Sans rapport", order: 3);
        Module draftModule = await Seed.ModuleAsync(Db, author, ContentStatus.Draft, "en", order: 1);
        await Seed.LessonAsync(Db, draftModule, author, ContentStatus.Published, title: "Plante d'un module caché");
        Module fr = await Seed.ModuleAsync(Db, author, ContentStatus.Published, "fr", order: 2);
        Lesson french = await Seed.LessonAsync(Db, fr, author, ContentStatus.Published, title: "La plante carnivore");

        SearchResult all = await Search.Search(query, SearchScope.Tutorial, language: null, limit: 20);

        Assert.Equal([byTitle.Slug, bySummary.Slug, french.Slug], all.Lessons.Select(l => l.Slug));
        SearchLessonItem first = all.Lessons[0];
        Assert.Equal(en.Slug, first.ModuleSlug);
        Assert.Equal(en.Title, first.ModuleTitle);
        Assert.Equal("en", first.Language);
        Assert.Empty(all.Topics);
        Assert.Empty(all.Tags);

        SearchResult onlyFrench = await Search.Search(query, SearchScope.Tutorial, language: "fr", limit: 20);
        Assert.Equal(french.Slug, Assert.Single(onlyFrench.Lessons).Slug);

        SearchResult limited = await Search.Search(query, SearchScope.Tutorial, language: null, limit: 1);
        Assert.Equal(byTitle.Slug, Assert.Single(limited.Lessons).Slug);
    }

    [Fact]
    public async Task Topics_match_title_or_body_case_insensitively_excluding_drafts_and_deleted()
    {
        User author = await Seed.UserAsync(Db, Roles.User);
        Topic byTitle = await Seed.TopicAsync(Db, author, TopicStatus.Published, "en", title: "Zombie AI guide", createdAt: Seed.Epoch);
        Topic byBody = await Seed.TopicAsync(Db, author, TopicStatus.Published, "en", title: "Walking patterns",
            body: "How the ZOMBIES walk", createdAt: Seed.Epoch.AddHours(1));
        Topic french = await Seed.TopicAsync(Db, author, TopicStatus.Published, "fr", title: "Zombie en français", createdAt: Seed.Epoch.AddHours(2));
        await Seed.TopicAsync(Db, author, TopicStatus.Draft, "en", title: "zombie draft");
        await Seed.TopicAsync(Db, author, TopicStatus.Archived, "en", title: "zombie archived");
        await Seed.TopicAsync(Db, author, TopicStatus.Published, "en", title: "zombie removed", isDeleted: true);
        await Seed.TopicAsync(Db, author, TopicStatus.Published, "en", title: "Peashooter");

        SearchResult all = await Search.Search("zOmBiE", SearchScope.Forum, language: null, limit: 20);

        Assert.Equal(
            new[] { byTitle.Slug, byBody.Slug, french.Slug }.Order(),
            all.Topics.Select(t => t.Slug).Order());
        Assert.All(all.Topics, t => Assert.Equal(TopicStatus.Published, t.Status));
        Assert.Empty(all.Lessons);

        SearchResult english = await Search.Search("zombie", SearchScope.Forum, language: "en", limit: 20);
        Assert.Equal(
            new[] { byTitle.Slug, byBody.Slug }.Order(),
            english.Topics.Select(t => t.Slug).Order());
    }

    [Fact]
    public async Task Popular_tags_count_public_topics_only_ordered_by_count_then_name()
    {
        User author = await Seed.UserAsync(Db, Roles.User);
        Topic en1 = await Seed.TopicAsync(Db, author, TopicStatus.Published, "en", title: "First");
        Topic en2 = await Seed.TopicAsync(Db, author, TopicStatus.Published, "en", title: "Second");
        Topic fr1 = await Seed.TopicAsync(Db, author, TopicStatus.Published, "fr", title: "Troisième");
        Topic draft = await Seed.TopicAsync(Db, author, TopicStatus.Draft, "en", title: "Brouillon");
        Topic archived = await Seed.TopicAsync(Db, author, TopicStatus.Archived, "en", title: "Archivé");

        await Seed.TagAsync(Db, "modding", en1, en2, draft);
        await Seed.TagAsync(Db, "tools", fr1);
        await Seed.TagAsync(Db, "alpha", en2);
        await Seed.TagAsync(Db, "projet-secret", draft, archived);

        SearchResult global = await Search.Search(null, SearchScope.All, language: null, limit: 20);
        Assert.Equal(
            [("modding", 2), ("alpha", 1), ("tools", 1)],
            global.Tags.Select(t => (t.Tag, t.Count)));
        Assert.Empty(global.Lessons);
        Assert.Empty(global.Topics);

        SearchResult french = await Search.Search(null, SearchScope.Forum, language: "fr", limit: 20);
        Assert.Equal([("tools", 1)], french.Tags.Select(t => (t.Tag, t.Count)));

        // Terme : ILIKE sur le nom du tag, le titre et le corps des sujets publics.
        SearchResult byTagName = await Search.Search("TOOLS", SearchScope.Forum, language: null, limit: 20);
        Assert.Equal([("tools", 1)], byTagName.Tags.Select(t => (t.Tag, t.Count)));
        SearchResult byTitle = await Search.Search("second", SearchScope.Forum, language: null, limit: 20);
        Assert.Equal([("alpha", 1), ("modding", 1)], byTitle.Tags.Select(t => (t.Tag, t.Count)));

        SearchResult secret = await Search.Search("secret", SearchScope.Forum, language: null, limit: 20);
        Assert.Empty(secret.Tags);
    }

    [Fact]
    public async Task Popular_tags_are_capped_at_twenty()
    {
        User author = await Seed.UserAsync(Db, Roles.User);
        Topic topic = await Seed.TopicAsync(Db, author, TopicStatus.Published);
        for (int i = 0; i < 22; i++)
            await Seed.TagAsync(Db, $"tag-{i:D2}", topic);

        SearchResult result = await Search.Search(null, SearchScope.Forum, language: null, limit: 20);

        Assert.Equal(20, result.Tags.Count);
        Assert.Equal("tag-00", result.Tags[0].Tag);
        Assert.Equal("tag-19", result.Tags[^1].Tag);
    }
}
