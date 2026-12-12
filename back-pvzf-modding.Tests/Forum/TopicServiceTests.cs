using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Forum
{
    /// <summary>
    /// Tests de la façade TopicService sur EF InMemory : création/édition/suppression,
    /// validation de contenu et délégation aux services extraits (lectures, cycle de vie,
    /// traductions). Les lectures, actions de modération et traductions sont couvertes en
    /// détail dans TopicQueryServiceTests, TopicControlServiceTests et TopicTranslationServiceTests.
    /// </summary>
    public class TopicServiceTests : ForumTestBase
    {
        private TopicService NewService()
        {
            TopicTranslationService translations = new(Db, Audit);
            return new TopicService(
                Db,
                new SlugService(Db),
                Audit,
                Uploads,
                new TopicQueryService(Db, new LanguageResolver(), HttpContextWith(), translations),
                new TopicControlService(Db, Notifications, Audit),
                translations);
        }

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
            topic.BodyMarkdown = $"![img](uploads/users/{UserId}/forum/abc.webp)";
            await Db.SaveChangesAsync();
            SeedComment(topic.Id, UserId);

            ServiceResult result = await NewService().Delete(UserId, Roles.User, topic.Id);

            Assert.True(result.Success);
            Assert.False(await Db.Topics.AnyAsync(t => t.Id == topic.Id));
            Assert.Contains($"uploads/users/{UserId}/forum/abc.webp", Uploads.DeletedWithDerivatives);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_DELETED");
        }

        [Fact]
        public async Task Delete_CleansEachBodyOnlyForItsOwnAuthor()
        {
            // Le topic de UserId cite une image d'OtherUserId ; un commentaire d'OtherUserId cite
            // une image de UserId. Seul ce que chaque auteur possède est libéré.
            Topic topic = SeedTopic(UserId);
            topic.BodyMarkdown =
                $"![own](uploads/users/{UserId}/forum/topic.webp) ![stolen](uploads/users/{OtherUserId}/forum/victim.webp)";
            await Db.SaveChangesAsync();
            Comment comment = SeedComment(topic.Id, OtherUserId);
            comment.BodyMarkdown =
                $"![own](uploads/users/{OtherUserId}/forum/reply.webp) ![stolen](uploads/users/{UserId}/lesson/victim.png)";
            await Db.SaveChangesAsync();

            ServiceResult result = await NewService().Delete(UserId, Roles.User, topic.Id);

            Assert.True(result.Success);
            Assert.Equal(
                new[] { $"uploads/users/{UserId}/forum/topic.webp", $"uploads/users/{OtherUserId}/forum/reply.webp" },
                Uploads.DeletedWithDerivatives.Order(StringComparer.Ordinal));
        }

        [Fact]
        public async Task Delete_ByAdmin_LogsTargetAuthorSuffix()
        {
            Topic topic = SeedTopic(UserId);
            ServiceResult result = await NewService().Delete(AdminId, Roles.Admin, topic.Id);
            Assert.True(result.Success);
            Assert.Contains(Audit.Entries, e => e.action == "TOPIC_DELETED" && e.message.Contains("auteur cible"));
        }

        // ----------------------------- Délégation -----------------------------

        /// <summary>
        /// La façade route chaque méthode déléguée vers le service extrait correspondant
        /// (lectures, cycle de vie, traductions). Les comportements détaillés sont couverts
        /// dans les suites dédiées.
        /// </summary>
        [Fact]
        public async Task Facade_DelegatesToExtractedServices()
        {
            TopicService svc = NewService();
            Topic draft = SeedTopic(UserId, language: "en", status: TopicStatus.Draft);
            Topic published = SeedTopic(UserId, language: "fr");

            Assert.NotNull(await svc.GetBySlug(published.Slug, null, null));
            Assert.Equal(1, (await svc.List(new TopicQuery(AllLanguages: true), null)).Total);

            Assert.True((await svc.Publish(UserId, draft.Id)).Success);
            Assert.True((await svc.Pin(draft.Id, true)).Success);
            Assert.True((await svc.Lock(draft.Id, true)).Success);

            Comment c = SeedComment(draft.Id, OtherUserId);
            Assert.True((await svc.AcceptAnswer(UserId, Roles.User, draft.Id, c.Id)).Success);

            // ExecuteUpdate non traduisible InMemory : seule la garde slug vide est exécutable.
            await svc.IncrementView("   ");

            Assert.True((await svc.ToggleBookmark(OtherUserId, Roles.User, published.Id)).Success);
            Assert.True((await svc.LinkTranslation(UserId, Roles.User, draft.Id, published.Slug)).Success);
        }
    }
}
