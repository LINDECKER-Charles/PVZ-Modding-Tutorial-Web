using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Tests TopicService sur EF InMemory : création/édition/suppression, validation de contenu,
    /// lecture détaillée (visibilité brouillon/masquage/soft-delete), liste (tris/pagination/filtre
    /// langue), publication, pin/lock, acceptation de réponse, bookmark et liaison de traduction.
    /// ILike (recherche) et ExecuteUpdate (IncrementView) ne sont pas traduisibles InMemory : seules
    /// les branches accessibles sont couvertes.
    /// </summary>
    public class TopicServiceTests : ForumTestBase
    {
        private TopicService NewService(IHttpContextAccessor? http = null) =>
            new(
                Db,
                new SlugService(Db),
                Notifications,
                Audit,
                new LanguageResolver(),
                http ?? HttpContextWith(),
                Uploads);

        private static CreateTopicRequest CreateReq(
            string title = "Mon super sujet",
            TopicType type = TopicType.Question,
            string body = "Voici le corps du sujet, bien rempli.",
            string? excerpt = null,
            int? categoryId = null,
            IReadOnlyList<string>? tags = null,
            IReadOnlyList<CodeSnippetInput>? snippets = null,
            bool publish = true,
            string? language = null) =>
            new(title, type, body, excerpt, categoryId, tags, snippets, publish, language);

        // ----------------------------- Create -----------------------------

        [Fact]
        public async Task Create_BannedActor_Fails()
        {
            ServiceResult<string> result = await NewService().Create(UserId, Roles.Banned, CreateReq());
            Assert.False(result.Success);
            Assert.Equal("Action non autorisée.", result.Message);
        }

        [Fact]
        public async Task Create_TutorialByNonModder_Fails()
        {
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(type: TopicType.Tutorial));
            Assert.False(result.Success);
            Assert.Contains("modeurs", result.Message);
        }

        [Fact]
        public async Task Create_TutorialByModder_Succeeds()
        {
            ServiceResult<string> result = await NewService().Create(ModderId, Roles.Moddeur, CreateReq(type: TopicType.Tutorial));
            Assert.True(result.Success);
            Topic topic = await Db.Topics.SingleAsync(t => t.Slug == result.Data);
            Assert.Equal(TopicType.Tutorial, topic.Type);
        }

        [Theory]
        [InlineData("ab")]                       // trop court
        [InlineData("")]                          // vide
        public async Task Create_InvalidTitle_Fails(string title)
        {
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(title: title));
            Assert.False(result.Success);
            Assert.Contains("titre", result.Message);
        }

        [Fact]
        public async Task Create_EmptyBody_Fails()
        {
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(body: "   "));
            Assert.False(result.Success);
            Assert.Contains("corps", result.Message);
        }

        [Fact]
        public async Task Create_ExcerptTooLong_Fails()
        {
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(excerpt: new string('x', 281)));
            Assert.False(result.Success);
            Assert.Contains("résumé", result.Message);
        }

        [Fact]
        public async Task Create_UnknownCategory_Fails()
        {
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(categoryId: 999));
            Assert.False(result.Success);
            Assert.Equal("Catégorie introuvable.", result.Message);
        }

        [Fact]
        public async Task Create_TooManySnippets_Fails()
        {
            var snippets = Enumerable.Range(0, 21)
                .Select(i => new CodeSnippetInput(null, null, "csharp", "code", i))
                .ToList();
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(snippets: snippets));
            Assert.False(result.Success);
            Assert.Contains("extraits de code", result.Message);
        }

        [Fact]
        public async Task Create_EmptySnippetCode_Fails()
        {
            var snippets = new List<CodeSnippetInput> { new(null, null, "csharp", "   ", 0) };
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(snippets: snippets));
            Assert.False(result.Success);
            Assert.Contains("vide", result.Message);
        }

        [Fact]
        public async Task Create_UnsupportedSnippetLanguage_Fails()
        {
            var snippets = new List<CodeSnippetInput> { new(null, null, "brainfuck", "code", 0) };
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(snippets: snippets));
            Assert.False(result.Success);
            Assert.Contains("Langage non supporté", result.Message);
        }

        [Fact]
        public async Task Create_TooManyTags_Fails()
        {
            var tags = Enumerable.Range(0, 9).Select(i => $"tag{i}").ToList();
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(tags: tags));
            Assert.False(result.Success);
            Assert.Contains("tags", result.Message);
        }

        [Fact]
        public async Task Create_Draft_PersistsWithDraftStatus()
        {
            ServiceResult<string> result = await NewService().Create(UserId, Roles.User, CreateReq(publish: false));
            Assert.True(result.Success);
            Topic topic = await Db.Topics.SingleAsync(t => t.Slug == result.Data);
            Assert.Equal(TopicStatus.Draft, topic.Status);
        }

        [Fact]
        public async Task Create_HappyPath_PersistsSnippetsTagsAndAudits()
        {
            int catId = SeedCategory();
            var snippets = new List<CodeSnippetInput> { new("titre", "f.cs", "CSharp", "  var x = 1;  ", 0) };
            var tags = new List<string> { "Net Modding", "EF" };

            ServiceResult<string> result = await NewService().Create(
                UserId, Roles.User, CreateReq(categoryId: catId, tags: tags, snippets: snippets, excerpt: "  un résumé  "));

            Assert.True(result.Success);
            Topic topic = await Db.Topics
                .Include(t => t.CodeSnippets)
                .Include(t => t.TopicTags).ThenInclude(tt => tt.Tag)
                .SingleAsync(t => t.Slug == result.Data);

            Assert.Equal(catId, topic.CategoryId);
            Assert.Equal("un résumé", topic.Excerpt);
            CodeSnippet snippet = Assert.Single(topic.CodeSnippets);
            Assert.Equal("csharp", snippet.Language);   // normalisé lower
            Assert.Equal("var x = 1;", snippet.Code);    // trimé
            Assert.Equal(2, topic.TopicTags.Count);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_CREATED");
        }

        [Fact]
        public async Task Create_LanguageResolution_UsesExplicitThenAuthorPreference()
        {
            // Langue explicite supportée prime.
            ServiceResult<string> withExplicit = await NewService().Create(UserId, Roles.User, CreateReq(language: "FR"));
            Topic t1 = await Db.Topics.SingleAsync(t => t.Slug == withExplicit.Data);
            Assert.Equal("fr", t1.Language);   // canonicalisée

            // Sans langue (ou non supportée) : préférence de l'auteur.
            Db.Users.Single(u => u.Id == OtherUserId).PreferredLanguage = "es";
            await Db.SaveChangesAsync();
            ServiceResult<string> fallback = await NewService().Create(OtherUserId, Roles.User, CreateReq(language: "klingon"));
            Topic t2 = await Db.Topics.SingleAsync(t => t.Slug == fallback.Data);
            Assert.Equal("es", t2.Language);
        }

        // ----------------------------- Update -----------------------------

        [Fact]
        public async Task Update_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Update(UserId, Roles.Banned, topic.Id, new UpdateTopicRequest(null, null, null, null, null, null));
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Update_UnknownTopic_Fails()
        {
            ServiceResult result = await NewService().Update(UserId, Roles.User, 999, new UpdateTopicRequest("Nouveau titre", null, null, null, null, null));
            Assert.False(result.Success);
            Assert.Equal("Topic introuvable.", result.Message);
        }

        [Fact]
        public async Task Update_NotAuthorNotAdmin_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Update(OtherUserId, Roles.User, topic.Id, new UpdateTopicRequest("Nouveau titre", null, null, null, null, null));
            Assert.False(result.Success);
            Assert.Equal("Action non autorisée.", result.Message);
        }

        [Fact]
        public async Task Update_AdminCanMutateOthers()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Update(AdminId, Roles.Admin, topic.Id, new UpdateTopicRequest("Titre révisé par admin", null, null, null, null, null));
            Assert.True(result.Success);
            Topic reloaded = await Db.Topics.SingleAsync(t => t.Id == topic.Id);
            Assert.Equal("Titre révisé par admin", reloaded.Title);
        }

        [Fact]
        public async Task Update_InvalidContent_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Update(UserId, Roles.User, topic.Id, new UpdateTopicRequest("ab", null, null, null, null, null));
            Assert.False(result.Success);
            Assert.Contains("titre", result.Message);
        }

        [Fact]
        public async Task Update_UnknownCategory_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Update(UserId, Roles.User, topic.Id, new UpdateTopicRequest(null, null, null, 999, null, null));
            Assert.False(result.Success);
            Assert.Equal("Catégorie introuvable.", result.Message);
        }

        [Fact]
        public async Task Update_ReplacesSnippetsTagsLanguageAndAudits()
        {
            int catId = SeedCategory();
            ServiceResult<string> created = await NewService().Create(
                UserId, Roles.User,
                CreateReq(tags: new List<string> { "old" }, snippets: new List<CodeSnippetInput> { new(null, null, "csharp", "old", 0) }));
            Topic topic = await Db.Topics.Include(t => t.TopicTags).Include(t => t.CodeSnippets).SingleAsync(t => t.Slug == created.Data);

            ServiceResult result = await NewService().Update(
                UserId, Roles.User, topic.Id,
                new UpdateTopicRequest(
                    "Titre mis à jour ici",
                    "Nouveau corps de message.",
                    "nouveau résumé",
                    catId,
                    new List<string> { "fresh", "new" },
                    new List<CodeSnippetInput> { new(null, null, "lua", "print('hi')", 0) },
                    "fr"));

            Assert.True(result.Success);
            Topic reloaded = await Db.Topics
                .Include(t => t.TopicTags).ThenInclude(tt => tt.Tag)
                .Include(t => t.CodeSnippets)
                .SingleAsync(t => t.Id == topic.Id);

            Assert.Equal("fr", reloaded.Language);
            Assert.Equal(catId, reloaded.CategoryId);
            Assert.Equal(2, reloaded.TopicTags.Count);
            Assert.Equal("lua", Assert.Single(reloaded.CodeSnippets).Language);
            Assert.NotNull(reloaded.UpdatedAt);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_UPDATED");
        }

        // ----------------------------- Delete -----------------------------

        [Fact]
        public async Task Delete_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Delete(UserId, Roles.Banned, topic.Id);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Delete_UnknownTopic_Fails()
        {
            ServiceResult result = await NewService().Delete(UserId, Roles.User, 999);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Delete_NotAuthorNotAdmin_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Delete(OtherUserId, Roles.User, topic.Id);
            Assert.False(result.Success);
            Assert.Equal("Action non autorisée.", result.Message);
        }

        [Fact]
        public async Task Delete_ByAuthor_RemovesTopicCleansMediaAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            topic.BodyMarkdown = "![img](uploads/forum-media/abc.webp)";
            await Db.SaveChangesAsync();
            SeedComment(topic.Id, UserId);

            ServiceResult result = await NewService().Delete(UserId, Roles.User, topic.Id);

            Assert.True(result.Success);
            Assert.False(await Db.Topics.AnyAsync(t => t.Id == topic.Id));
            Assert.Contains("uploads/forum-media/abc.webp", Uploads.DeletedWithDerivatives);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_DELETED");
        }

        [Fact]
        public async Task Delete_ByAdmin_LogsTargetAuthorSuffix()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Delete(AdminId, Roles.Admin, topic.Id);
            Assert.True(result.Success);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_DELETED" && e.message.Contains("auteur cible"));
        }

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
            ServiceResult<string> created = await NewService().Create(
                UserId, Roles.User,
                CreateReq(categoryId: catId, tags: new List<string> { "alpha" }, language: "en"));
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

        // ----------------------------- Publish -----------------------------

        [Fact]
        public async Task Publish_UnknownTopic_Fails()
        {
            ServiceResult result = await NewService().Publish(UserId, 999);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Publish_NotAuthor_Fails()
        {
            Topic topic = SeedTopic(UserId, status: TopicStatus.Draft);
            ServiceResult result = await NewService().Publish(OtherUserId, topic.Id);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Publish_AlreadyPublished_Fails()
        {
            Topic topic = SeedTopic(UserId, status: TopicStatus.Published);
            ServiceResult result = await NewService().Publish(UserId, topic.Id);
            Assert.False(result.Success);
            Assert.Contains("déjà publié", result.Message);
        }

        [Fact]
        public async Task Publish_DraftByAuthor_Succeeds()
        {
            Topic topic = SeedTopic(UserId, status: TopicStatus.Draft);
            ServiceResult result = await NewService().Publish(UserId, topic.Id);
            Assert.True(result.Success);
            Assert.Equal(TopicStatus.Published, (await Db.Topics.SingleAsync(t => t.Id == topic.Id)).Status);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_PUBLISHED");
        }

        // ----------------------------- Pin / Lock -----------------------------

        [Fact]
        public async Task Pin_UnknownTopic_Fails()
        {
            Assert.False((await NewService().Pin(999, true)).Success);
        }

        [Fact]
        public async Task Pin_TogglesAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Assert.True((await NewService().Pin(topic.Id, true)).Success);
            Assert.True((await Db.Topics.SingleAsync(t => t.Id == topic.Id)).IsPinned);
            Assert.True((await NewService().Pin(topic.Id, false)).Success);
            Assert.False((await Db.Topics.SingleAsync(t => t.Id == topic.Id)).IsPinned);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_PINNED");
        }

        [Fact]
        public async Task Lock_UnknownTopic_Fails()
        {
            Assert.False((await NewService().Lock(999, true)).Success);
        }

        [Fact]
        public async Task Lock_TogglesAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Assert.True((await NewService().Lock(topic.Id, true)).Success);
            Assert.True((await Db.Topics.SingleAsync(t => t.Id == topic.Id)).IsLocked);
            Assert.True((await NewService().Lock(topic.Id, false)).Success);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_LOCKED");
        }

        // ----------------------------- AcceptAnswer -----------------------------

        [Fact]
        public async Task AcceptAnswer_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            Assert.False((await NewService().AcceptAnswer(UserId, Roles.Banned, topic.Id, c.Id)).Success);
        }

        [Fact]
        public async Task AcceptAnswer_UnknownTopicOrComment_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Assert.Equal("Topic introuvable.", (await NewService().AcceptAnswer(UserId, Roles.User, 999, 1)).Message);
            Assert.Equal("Commentaire introuvable.", (await NewService().AcceptAnswer(UserId, Roles.User, topic.Id, 999)).Message);
        }

        [Fact]
        public async Task AcceptAnswer_CommentFromAnotherTopic_Fails()
        {
            Topic a = SeedTopic(UserId);
            Topic b = SeedTopic(UserId);
            Comment c = SeedComment(b.Id, OtherUserId);
            ServiceResult result = await NewService().AcceptAnswer(UserId, Roles.User, a.Id, c.Id);
            Assert.False(result.Success);
            Assert.Contains("n'appartient pas", result.Message);
        }

        [Fact]
        public async Task AcceptAnswer_NotOwnerNotModder_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);
            ServiceResult result = await NewService().AcceptAnswer(OtherUserId, Roles.User, topic.Id, c.Id);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task AcceptAnswer_ByOwner_SetsAcceptedNotifiesAndAudits()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, OtherUserId);

            ServiceResult result = await NewService().AcceptAnswer(UserId, Roles.User, topic.Id, c.Id);

            Assert.True(result.Success);
            Assert.Equal(c.Id, (await Db.Topics.SingleAsync(t => t.Id == topic.Id)).AcceptedAnswerId);
            Assert.Contains(Notifications.Created, n => n.userId == OtherUserId && n.type == "answer_accepted");
            Assert.Contains(Audit.Entries, e => e.action == "ANSWER_ACCEPTED");
        }

        [Fact]
        public async Task AcceptAnswer_ByModder_NoSelfNotification()
        {
            Topic topic = SeedTopic(UserId);
            Comment c = SeedComment(topic.Id, ModderId); // commentaire de l'acteur modérateur lui-même

            ServiceResult result = await NewService().AcceptAnswer(ModderId, Roles.Moddeur, topic.Id, c.Id);

            Assert.True(result.Success);
            Assert.DoesNotContain(Notifications.Created, n => n.type == "answer_accepted");
        }

        // ----------------------------- IncrementView -----------------------------

        [Fact]
        public async Task IncrementView_BlankSlug_NoThrow()
        {
            // ExecuteUpdate non supporté InMemory : seule la garde slug vide est exécutable sans provider relationnel.
            await NewService().IncrementView("   ");
        }

        // ----------------------------- ToggleBookmark -----------------------------

        [Fact]
        public async Task ToggleBookmark_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Assert.False((await NewService().ToggleBookmark(OtherUserId, Roles.Banned, topic.Id)).Success);
        }

        [Fact]
        public async Task ToggleBookmark_UnpublishedOrDeleted_Fails()
        {
            Topic draft = SeedTopic(UserId, status: TopicStatus.Draft);
            Assert.False((await NewService().ToggleBookmark(OtherUserId, Roles.User, draft.Id)).Success);

            Topic deleted = SeedTopic(UserId, isDeleted: true);
            Assert.False((await NewService().ToggleBookmark(OtherUserId, Roles.User, deleted.Id)).Success);
        }

        [Fact]
        public async Task ToggleBookmark_AddsThenRemoves()
        {
            Topic topic = SeedTopic(UserId);

            ServiceResult<BookmarkState> first = await NewService().ToggleBookmark(OtherUserId, Roles.User, topic.Id);
            Assert.True(first.Success);
            Assert.True(first.Data!.IsSaved);
            Assert.True(await Db.TopicBookmarks.AnyAsync(b => b.TopicId == topic.Id && b.UserId == OtherUserId));

            ServiceResult<BookmarkState> second = await NewService().ToggleBookmark(OtherUserId, Roles.User, topic.Id);
            Assert.False(second.Data!.IsSaved);
            Assert.False(await Db.TopicBookmarks.AnyAsync(b => b.TopicId == topic.Id && b.UserId == OtherUserId));
        }

        // ----------------------------- LinkTranslation -----------------------------

        [Fact]
        public async Task LinkTranslation_BannedActor_Fails()
        {
            Topic topic = SeedTopic(UserId);
            Assert.False((await NewService().LinkTranslation(UserId, Roles.Banned, topic.Id, "x")).Success);
        }

        [Fact]
        public async Task LinkTranslation_UnknownSourceTopic_Fails()
        {
            Assert.Equal("Topic introuvable.", (await NewService().LinkTranslation(UserId, Roles.User, 999, "x")).Message);
        }

        [Fact]
        public async Task LinkTranslation_NotAuthorNorModder_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().LinkTranslation(OtherUserId, Roles.User, topic.Id, "x");
            Assert.False(result.Success);
        }

        [Fact]
        public async Task LinkTranslation_EmptyTargetSlug_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, topic.Id, "   ");
            Assert.Equal("Slug cible requis.", result.Message);
        }

        [Fact]
        public async Task LinkTranslation_UnknownTarget_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, topic.Id, "nope");
            Assert.Equal("Topic cible introuvable.", result.Message);
        }

        [Fact]
        public async Task LinkTranslation_SelfLink_Fails()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, topic.Id, topic.Slug);
            Assert.Contains("lui-même", result.Message);
        }

        [Fact]
        public async Task LinkTranslation_SameLanguage_Fails()
        {
            Topic a = SeedTopic(UserId, language: "en");
            Topic b = SeedTopic(UserId, language: "en");
            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, a.Id, b.Slug);
            Assert.Contains("même langue", result.Message);
        }

        [Fact]
        public async Task LinkTranslation_DistinctLanguages_SharesGroupAndAudits()
        {
            Topic en = SeedTopic(UserId, language: "en");
            Topic fr = SeedTopic(UserId, language: "fr");

            ServiceResult result = await NewService().LinkTranslation(UserId, Roles.User, en.Id, fr.Slug);

            Assert.True(result.Success);
            Topic enReloaded = await Db.Topics.SingleAsync(t => t.Id == en.Id);
            Topic frReloaded = await Db.Topics.SingleAsync(t => t.Id == fr.Id);
            Assert.NotNull(enReloaded.TranslationGroupId);
            Assert.Equal(enReloaded.TranslationGroupId, frReloaded.TranslationGroupId);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_TRANSLATION_LINKED");
        }

        [Fact]
        public async Task LinkTranslation_ByModderOnOthersTopic_Succeeds()
        {
            Topic en = SeedTopic(UserId, language: "en");
            Topic fr = SeedTopic(UserId, language: "fr");
            ServiceResult result = await NewService().LinkTranslation(ModderId, Roles.Moddeur, en.Id, fr.Slug);
            Assert.True(result.Success);
        }
    }
}
