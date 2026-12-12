using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Tests TopicQueryService sur EF InMemory : lecture détaillée (visibilité
    /// brouillon/masquage/soft-delete, vote/bookmark/traductions) et liste (tris, pagination,
    /// filtres catégorie/tag/auteur/langue). ILike (recherche) et ExecuteUpdate (IncrementView)
    /// ne sont pas traduisibles InMemory : seules les branches accessibles sont couvertes.
    /// </summary>
    public class TopicQueryServiceTests : ForumTestBase
    {
        private TopicQueryService NewService(IHttpContextAccessor? http = null) =>
            new(Db, new LanguageResolver(), http ?? HttpContextWith(), new TopicTranslationService(Db, Audit));

        // ----------------------------- GetBySlug -----------------------------

        [Fact]
        public async Task GetBySlug_BlankSlug_ReturnsNull()
        {
            Assert.Null(await NewService().GetBySlug("  ", null, null));
        }

        [Fact]
        public async Task GetBySlug_Unknown_ReturnsNull()
        {
            Assert.Null(await NewService().GetBySlug("inexistant", null, null));
        }

        [Fact]
        public async Task CategorySlug_ExposedOnDetailAndListItems_ForClientTranslation()
        {
            int categoryId = SeedCategory("entraide", "Entraide");
            Topic topic = SeedTopic(UserId, categoryId: categoryId);
            SeedTopic(UserId);

            TopicDetail? detail = await NewService().GetBySlug(topic.Slug, null, null);
            Assert.Equal("entraide", detail!.CategorySlug);
            Assert.Equal("Entraide", detail.CategoryName);

            PagedResult<TopicListItem> page = await NewService().List(new TopicQuery(AllLanguages: true), null);
            Assert.Contains(page.Items, i => i.Id == topic.Id && i.CategorySlug == "entraide");
            Assert.Contains(page.Items, i => i.Id != topic.Id && i.CategorySlug == null);
        }

        [Fact]
        public async Task GetBySlug_DraftHiddenFromAnonymous_VisibleToAuthor()
        {
            Topic topic = SeedTopic(UserId, status: TopicStatus.Draft);
            Assert.Null(await NewService().GetBySlug(topic.Slug, null, null));
            Assert.Null(await NewService().GetBySlug(topic.Slug, OtherUserId, Roles.User));

            TopicDetail? asAuthor = await NewService().GetBySlug(topic.Slug, UserId, Roles.User);
            Assert.NotNull(asAuthor);

            TopicDetail? asAdmin = await NewService().GetBySlug(topic.Slug, AdminId, Roles.Admin);
            Assert.NotNull(asAdmin);
        }

        [Fact]
        public async Task GetBySlug_SoftDeleted_VisibleOnlyToAdmin()
        {
            Topic topic = SeedTopic(UserId, isDeleted: true);
            Assert.Null(await NewService().GetBySlug(topic.Slug, UserId, Roles.User));
            Assert.NotNull(await NewService().GetBySlug(topic.Slug, AdminId, Roles.Admin));
        }

        [Fact]
        public async Task GetBySlug_Hidden_BodyHiddenForNonStaff_ExposedForStaff()
        {
            Topic topic = SeedTopic(UserId);
            topic.HiddenAt = DateTime.UtcNow;
            topic.HiddenReason = "hors-sujet";
            await Db.SaveChangesAsync();

            TopicDetail? asUser = await NewService().GetBySlug(topic.Slug, UserId, Roles.User);
            Assert.NotNull(asUser);
            Assert.True(asUser!.IsHidden);
            Assert.Equal("hors-sujet", asUser.HiddenReason);
            Assert.Equal(string.Empty, asUser.BodyMarkdown);

            TopicDetail? asMod = await NewService().GetBySlug(topic.Slug, ModderId, Roles.Moddeur);
            Assert.Equal("corps du topic", asMod!.BodyMarkdown);
        }

        [Fact]
        public async Task GetBySlug_Hidden_CodeSnippetsFollowTheBody()
        {
            Topic topic = SeedTopic(UserId);
            topic.HiddenAt = DateTime.UtcNow;
            topic.HiddenReason = "fuite";
            Db.CodeSnippets.Add(new CodeSnippet { TopicId = topic.Id, Code = "secret();", Language = "csharp", Order = 0 });
            await Db.SaveChangesAsync();

            TopicDetail? anonymous = await NewService().GetBySlug(topic.Slug, null, null);
            Assert.Empty(anonymous!.Snippets);
            TopicDetail? asUser = await NewService().GetBySlug(topic.Slug, OtherUserId, Roles.User);
            Assert.Empty(asUser!.Snippets);

            TopicDetail? asMod = await NewService().GetBySlug(topic.Slug, ModderId, Roles.Moddeur);
            Assert.Equal("secret();", Assert.Single(asMod!.Snippets).Code);
        }

        [Fact]
        public async Task GetBySlug_ReturnsVoteBookmarkAndTranslations()
        {
            Topic en = SeedTopic(UserId, language: "en");
            Topic fr = SeedTopic(UserId, language: "fr");
            Guid group = Guid.NewGuid();
            en.TranslationGroupId = group;
            fr.TranslationGroupId = group;
            Db.Votes.Add(new Vote { UserId = UserId, TopicId = en.Id, Value = 1, CreatedAt = DateTime.UtcNow });
            Db.TopicBookmarks.Add(new TopicBookmark { UserId = UserId, TopicId = en.Id, CreatedAt = DateTime.UtcNow });
            await Db.SaveChangesAsync();

            TopicDetail? detail = await NewService().GetBySlug(en.Slug, UserId, Roles.User);
            Assert.NotNull(detail);
            Assert.Equal(1, detail!.MyVote);
            Assert.True(detail.IsSaved);
            TopicTranslationLink link = Assert.Single(detail.Translations);
            Assert.Equal("fr", link.Language);
        }

        // ----------------------------- List -----------------------------

        [Fact]
        public async Task List_PublicExcludesDeletedDraftAndOtherLanguages()
        {
            SeedTopic(UserId, language: "en");
            SeedTopic(UserId, language: "en", status: TopicStatus.Draft);
            SeedTopic(UserId, language: "en", isDeleted: true);
            SeedTopic(UserId, language: "fr");

            PagedResult<TopicListItem> result = await NewService(HttpContextWith(langClaim: "en"))
                .List(new TopicQuery(), null);

            Assert.Equal(1, result.Total);
            Assert.All(result.Items, i => Assert.Equal("en", i.Language));
        }

        [Fact]
        public async Task List_CapsThePageSize()
        {
            SeedTopic(UserId, language: "en");

            PagedResult<TopicListItem> result = await NewService(HttpContextWith(langClaim: "en"))
                .List(new TopicQuery(Limit: 1_000_000), null);

            Assert.Equal(TopicQueryService.MaxPageSize, result.Limit);
        }

        [Fact]
        public async Task List_AllLanguages_DisablesLanguageFilter()
        {
            SeedTopic(UserId, language: "en");
            SeedTopic(UserId, language: "fr");

            PagedResult<TopicListItem> result = await NewService(HttpContextWith(langClaim: "en"))
                .List(new TopicQuery(AllLanguages: true), null);

            Assert.Equal(2, result.Total);
        }

        [Fact]
        public async Task List_ExplicitLanguageFilter()
        {
            SeedTopic(UserId, language: "en");
            SeedTopic(UserId, language: "fr");

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Language: "fr"), null);

            TopicListItem item = Assert.Single(result.Items);
            Assert.Equal("fr", item.Language);
        }

        [Fact]
        public async Task List_MineIncludesDraftsForOwner()
        {
            SeedTopic(UserId, language: "en", status: TopicStatus.Draft);
            SeedTopic(UserId, language: "en", status: TopicStatus.Published);

            PagedResult<TopicListItem> result = await NewService(HttpContextWith(langClaim: "en"))
                .List(new TopicQuery(Mine: true, AllLanguages: true), UserId);

            Assert.Equal(2, result.Total);
        }

        [Fact]
        public async Task List_MineWithStatusFilter()
        {
            SeedTopic(UserId, language: "en", status: TopicStatus.Draft);
            SeedTopic(UserId, language: "en", status: TopicStatus.Published);

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Mine: true, AllLanguages: true, Status: TopicStatus.Draft), UserId);

            Assert.Equal(1, result.Total);
        }

        [Fact]
        public async Task List_FilterByType()
        {
            SeedTopic(ModderId, language: "en", type: TopicType.Tutorial);
            SeedTopic(UserId, language: "en", type: TopicType.Question);

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Type: TopicType.Tutorial, AllLanguages: true), null);

            Assert.Equal(TopicType.Tutorial, Assert.Single(result.Items).Type);
        }

        [Fact]
        public async Task List_FilterByCategoryTagAndAuthor()
        {
            int catId = SeedCategory("cat-x", "Cat X");
            Topic tagged = SeedTopic(UserId, language: "en", categoryId: catId);
            Tag tag = new() { Slug = "alpha", Name = "alpha" };
            Db.Tags.Add(tag);
            Db.TopicTags.Add(new TopicTag { Topic = tagged, Tag = tag });
            await Db.SaveChangesAsync();
            SeedTopic(OtherUserId, language: "en");

            Assert.Equal(1, (await NewService().List(new TopicQuery(Category: "cat-x", AllLanguages: true), null)).Total);
            Assert.Equal(1, (await NewService().List(new TopicQuery(Tag: "alpha", AllLanguages: true), null)).Total);
            Assert.Equal(1, (await NewService().List(new TopicQuery(Author: "user", AllLanguages: true), null)).Total);
        }

        [Fact]
        public async Task List_HideResolvedExcludesAnsweredTopics()
        {
            Topic resolved = SeedTopic(UserId, language: "en");
            Comment c = SeedComment(resolved.Id, UserId);
            resolved.AcceptedAnswerId = c.Id;
            SeedTopic(UserId, language: "en");
            await Db.SaveChangesAsync();

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(HideResolved: true, AllLanguages: true), null);

            Assert.Equal(1, result.Total);
        }

        [Fact]
        public async Task List_Unanswered_ExcludesTopicsWithActiveComments()
        {
            Topic withComment = SeedTopic(UserId, language: "en");
            SeedComment(withComment.Id, UserId);
            SeedTopic(UserId, language: "en"); // sans commentaire

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Sort: TopicSort.Unanswered, AllLanguages: true), null);

            Assert.Equal(1, result.Total);
        }

        [Fact]
        public async Task List_PinnedFirst_ThenRecent()
        {
            SeedTopic(UserId, language: "en", lastActivityAt: DateTime.UtcNow.AddHours(-1));
            Topic pinned = SeedTopic(UserId, language: "en", isPinned: true, lastActivityAt: DateTime.UtcNow.AddDays(-10));

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Sort: TopicSort.Recent, AllLanguages: true), null);

            Assert.Equal(pinned.Id, result.Items[0].Id);
            Assert.True(result.Items[0].IsPinned);
        }

        [Theory]
        [InlineData(TopicSort.Popular)]
        [InlineData(TopicSort.MostCommented)]
        [InlineData(TopicSort.Top)]
        public async Task List_OtherSorts_ReturnAllPublished(TopicSort sort)
        {
            SeedTopic(UserId, language: "en");
            SeedTopic(UserId, language: "en");

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Sort: sort, AllLanguages: true), null);

            Assert.Equal(2, result.Total);
        }

        [Fact]
        public async Task List_Hot_ScoresAndPaginatesInMemory()
        {
            Topic hot = SeedTopic(UserId, language: "en", lastActivityAt: DateTime.UtcNow);
            Db.Reactions.Add(new Reaction { UserId = UserId, TopicId = hot.Id, Type = ReactionType.Heart, CreatedAt = DateTime.UtcNow });
            SeedTopic(UserId, language: "en", lastActivityAt: DateTime.UtcNow.AddDays(-30));
            await Db.SaveChangesAsync();

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Sort: TopicSort.Hot, AllLanguages: true), null);

            Assert.Equal(2, result.Total);
            Assert.Equal(hot.Id, result.Items[0].Id);
        }

        [Fact]
        public async Task List_Pagination_RespectsLimitAndOffset()
        {
            for (int i = 0; i < 5; i++)
                SeedTopic(UserId, language: "en", lastActivityAt: DateTime.UtcNow.AddMinutes(-i));

            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Limit: 2, Offset: 1, AllLanguages: true), null);

            Assert.Equal(5, result.Total);
            Assert.Equal(2, result.Items.Count);
            Assert.Equal(2, result.Limit);
            Assert.Equal(1, result.Offset);
        }

        [Fact]
        public async Task List_NonPositiveLimitDefaultsTo20_NegativeOffsetClamped()
        {
            SeedTopic(UserId, language: "en");
            PagedResult<TopicListItem> result = await NewService()
                .List(new TopicQuery(Limit: 0, Offset: -5, AllLanguages: true), null);
            Assert.Equal(20, result.Limit);
            Assert.Equal(0, result.Offset);
        }

        [Fact]
        public async Task List_HiddenExcerptNullForNonStaff_VisibleForStaff()
        {
            Topic topic = SeedTopic(UserId, language: "en");
            topic.Excerpt = "résumé visible";
            topic.HiddenAt = DateTime.UtcNow;
            topic.HiddenReason = "motif";
            await Db.SaveChangesAsync();

            PagedResult<TopicListItem> asUser = await NewService(HttpContextWith(role: Roles.User))
                .List(new TopicQuery(AllLanguages: true), null);
            Assert.Null(Assert.Single(asUser.Items).Excerpt);

            PagedResult<TopicListItem> asStaff = await NewService(HttpContextWith(role: Roles.Moddeur))
                .List(new TopicQuery(AllLanguages: true), null);
            Assert.Equal("résumé visible", Assert.Single(asStaff.Items).Excerpt);
        }

        // ----------------------------- IncrementView -----------------------------

        [Fact]
        public async Task IncrementView_BlankSlug_NoThrow()
        {
            // ExecuteUpdate non supporté InMemory : seule la garde slug vide est exécutable sans provider relationnel.
            await NewService().IncrementView("   ");
        }
    }
}
