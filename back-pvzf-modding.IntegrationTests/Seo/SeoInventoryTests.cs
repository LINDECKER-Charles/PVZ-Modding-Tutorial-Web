using BoilerplateJWT.API_Layer.Dtos.Seo;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Seo;

/// <summary>
/// Inventaire du sitemap sur Postgres : visibilité anonyme traduite en SQL, gating du mini-cours
/// par son module (jointure), lastmod = max(date propre, enfant visible) calculé par un
/// <c>MAX</c> corrélé, dates relues en UTC (timestamptz).
/// </summary>
public sealed class SeoInventoryTests : DatabaseTest
{
    private static readonly DateTime T0 = Seed.Epoch;

    [Fact]
    public async Task Modules_and_lessons_publicly_reachable_only_with_lastmod_from_latest_published_lesson()
    {
        User author = await Seed.UserAsync(Db, Roles.Moddeur);

        Module published = await Seed.ModuleAsync(Db, author, ContentStatus.Published, language: "fr", createdAt: T0);
        Lesson recent = await Seed.LessonAsync(Db, published, author, ContentStatus.Published,
            createdAt: T0, updatedAt: T0.AddDays(5));
        Lesson older = await Seed.LessonAsync(Db, published, author, ContentStatus.Published, createdAt: T0.AddDays(1));
        // Brouillon plus récent : invisible sur la page du module, sans effet sur lastmod.
        Lesson draft = await Seed.LessonAsync(Db, published, author, ContentStatus.Draft,
            createdAt: T0, updatedAt: T0.AddDays(30));

        // Module modifié après son dernier mini-cours : sa propre date l'emporte.
        Module selfUpdated = await Seed.ModuleAsync(Db, author, ContentStatus.Published,
            createdAt: T0, updatedAt: T0.AddDays(9));
        await Seed.LessonAsync(Db, selfUpdated, author, ContentStatus.Published, createdAt: T0.AddDays(2));
        Module empty = await Seed.ModuleAsync(Db, author, ContentStatus.Published, createdAt: T0.AddDays(3));

        Module draftModule = await Seed.ModuleAsync(Db, author, ContentStatus.Draft);
        Lesson unreachable = await Seed.LessonAsync(Db, draftModule, author, ContentStatus.Published);
        Module archived = await Seed.ModuleAsync(Db, author, ContentStatus.Archived);

        IReadOnlyList<SitemapInventoryItem> inventory = await new AppServices(NewContext()).Seo.GetInventory();

        SitemapInventoryItem module = Single(inventory, "module", published.Slug);
        Assert.Equal("fr", module.Language);
        Assert.Null(module.TranslationGroupId);
        Assert.Equal(T0.AddDays(5), module.UpdatedAt);
        Assert.Equal(T0.AddDays(9), Single(inventory, "module", selfUpdated.Slug).UpdatedAt);
        Assert.Equal(T0.AddDays(3), Single(inventory, "module", empty.Slug).UpdatedAt);

        Assert.Equal(T0.AddDays(5), Single(inventory, "lesson", recent.Slug).UpdatedAt);
        Assert.Equal(T0.AddDays(1), Single(inventory, "lesson", older.Slug).UpdatedAt);
        Assert.Equal("fr", Single(inventory, "lesson", recent.Slug).Language);

        string[] hidden = [draft.Slug, draftModule.Slug, unreachable.Slug, archived.Slug];
        Assert.DoesNotContain(inventory, i => hidden.Contains(i.Slug));
        Assert.Equal(3 + 3, inventory.Count(i => i.Type is "module" or "lesson"));
    }

    [Fact]
    public async Task Topics_exclude_unpublished_deleted_and_hidden_with_lastmod_from_latest_visible_comment()
    {
        User author = await Seed.UserAsync(Db, Roles.User);
        User moderator = await Seed.UserAsync(Db, Roles.Moderateur);
        Guid group = Guid.NewGuid();

        Topic discussed = await Seed.TopicAsync(Db, author, TopicStatus.Published, language: "de",
            translationGroup: group, createdAt: T0);
        await Seed.CommentAsync(Db, discussed, author, createdAt: T0.AddDays(2));
        await Seed.CommentAsync(Db, discussed, author, createdAt: T0.AddDays(5), isDeleted: true);
        await Seed.CommentAsync(Db, discussed, author, createdAt: T0.AddDays(6), hiddenBy: moderator);

        Topic quiet = await Seed.TopicAsync(Db, author, TopicStatus.Published, createdAt: T0.AddDays(1));

        Topic[] excluded =
        [
            await Seed.TopicAsync(Db, author, TopicStatus.Draft, createdAt: T0),
            await Seed.TopicAsync(Db, author, TopicStatus.Archived, createdAt: T0),
            await Seed.TopicAsync(Db, author, TopicStatus.Published, createdAt: T0, isDeleted: true),
            await Seed.TopicAsync(Db, author, TopicStatus.Published, createdAt: T0, hiddenBy: moderator),
        ];

        IReadOnlyList<SitemapInventoryItem> inventory = await new AppServices(NewContext()).Seo.GetInventory();

        SitemapInventoryItem item = Single(inventory, "topic", discussed.Slug);
        Assert.Equal("de", item.Language);
        Assert.Equal(group, item.TranslationGroupId);
        Assert.Equal(T0.AddDays(2), item.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, item.UpdatedAt!.Value.Kind);

        Assert.Equal(T0.AddDays(1), Single(inventory, "topic", quiet.Slug).UpdatedAt);
        Assert.DoesNotContain(inventory, i => excluded.Any(t => t.Slug == i.Slug));
        Assert.Equal(2, inventory.Count);
    }

    [Fact]
    public async Task Empty_database_yields_empty_inventory()
    {
        Assert.Empty(await new AppServices(Db).Seo.GetInventory());
    }

    private static SitemapInventoryItem Single(IReadOnlyList<SitemapInventoryItem> inventory, string type, string slug) =>
        Assert.Single(inventory, i => i.Type == type && i.Slug == slug);
}
