using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Complète la couverture de <c>LessonService</c> sur les branches d'erreur et secondaires
    /// non exercées ailleurs : création de discussion (idempotence, gardes), agrégat
    /// <c>GetDiscussionInfo</c> (comptage MODDER+), versions (succès/introuvable), traductions
    /// (gardes, brouillons, ListTranslations).
    /// </summary>
    public sealed class LessonServiceCoverageTests : TutorialTestBase
    {
        private async Task<int> NewModuleAsync(string title = "Module", string lang = "fr", bool publish = true)
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest(title, null, lang, publish));
            return (await Db.Modules.OrderByDescending(m => m.Id).FirstAsync()).Id;
        }

        private async Task<(int id, string slug)> NewLessonAsync(int moduleId, string title = "Cours", bool publish = true, int? authorId = null)
        {
            string slug = (await Lessons.Create(authorId ?? ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: title, Summary: null, Publish: publish, BodyMarkdown: "corps"))).Data!;
            int id = (await Db.Lessons.SingleAsync(l => l.Slug == slug)).Id;
            return (id, slug);
        }

        // ----------------------------- CreateDiscussion -----------------------------

        [Fact]
        public async Task CreateDiscussion_Banned_Fails()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);

            ServiceResult<string> res = await Lessons.CreateDiscussion(UserId, Roles.Banned, id);
            Assert.False(res.Success);
        }

        [Fact]
        public async Task CreateDiscussion_UnknownLesson_Fails()
        {
            ServiceResult<string> res = await Lessons.CreateDiscussion(ModderId, Roles.Moddeur, 99999);
            Assert.False(res.Success);
            Assert.Equal("Mini-cours introuvable.", res.Message);
        }

        [Fact]
        public async Task CreateDiscussion_CreatesTopic_AndLinksLesson()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);

            ServiceResult<string> res = await Lessons.CreateDiscussion(ModderId, Roles.Moddeur, id);

            Assert.True(res.Success);
            Assert.NotNull(res.Data);
            Lesson lesson = await Db.Lessons.SingleAsync(l => l.Id == id);
            Assert.NotNull(lesson.DiscussionTopicId);

            Topic topic = await Db.Topics.SingleAsync(t => t.Slug == res.Data);
            Assert.Equal(lesson.DiscussionTopicId, topic.Id);
        }

        [Fact]
        public async Task CreateDiscussion_Idempotent_ReturnsExistingSlug()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);

            ServiceResult<string> first = await Lessons.CreateDiscussion(ModderId, Roles.Moddeur, id);
            ServiceResult<string> second = await Lessons.CreateDiscussion(ModderId, Roles.Moddeur, id);

            Assert.True(second.Success);
            Assert.Equal(first.Data, second.Data);
            Assert.Equal(1, await Db.Topics.CountAsync()); // pas de doublon
        }

        // ----------------------------- GetDiscussionInfo (via GetBySlug) -----------------------------

        [Fact]
        public async Task GetBySlug_DiscussionInfo_CountsModderParticipants()
        {
            int m = await NewModuleAsync();
            (int id, string slug) = await NewLessonAsync(m);

            // Discussion créée par un MODDER -> auteur compte comme participant MODDER+.
            ServiceResult<string> disc = await Lessons.CreateDiscussion(ModderId, Roles.Moddeur, id);
            int topicId = (await Db.Topics.SingleAsync(t => t.Slug == disc.Data)).Id;

            // Commentaires : un USER (ignoré) et un ADMIN (compté).
            Db.Comments.AddRange(
                new Comment { TopicId = topicId, AuthorId = UserId, BodyMarkdown = "q", CreatedAt = DateTime.UtcNow },
                new Comment { TopicId = topicId, AuthorId = AdminId, BodyMarkdown = "a", CreatedAt = DateTime.UtcNow });
            await Db.SaveChangesAsync();

            LessonDetail? detail = await Lessons.GetBySlug(slug, Roles.Moddeur, includeDrafts: true);

            Assert.Equal(disc.Data, detail!.DiscussionTopicSlug);
            // MODDER (auteur du topic) + ADMIN (commentaire) = 2.
            Assert.Equal(2, detail.DiscussionModderCount);
        }

        // ----------------------------- Versions -----------------------------

        [Fact]
        public async Task GetVersions_Success_ReturnsOrderedDescending()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);
            await Lessons.Update(ModderId, Roles.Moddeur, id, new UpdateLessonRequest("Version deux", null, "corps2", null));
            await Lessons.Update(ModderId, Roles.Moddeur, id, new UpdateLessonRequest("Version trois", null, "corps3", null));

            ServiceResult<IReadOnlyList<LessonVersionListItem>> res = await Lessons.GetVersions(Roles.Moddeur, id);

            Assert.True(res.Success);
            Assert.Equal(2, res.Data!.Count);
            Assert.True(res.Data[0].VersionNumber > res.Data[1].VersionNumber);
        }

        [Fact]
        public async Task GetVersions_UnknownLesson_Fails()
        {
            ServiceResult<IReadOnlyList<LessonVersionListItem>> res = await Lessons.GetVersions(Roles.Moddeur, 99999);
            Assert.False(res.Success);
        }

        [Fact]
        public async Task GetVersion_RequiresModder()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);
            await Lessons.Update(ModderId, Roles.Moddeur, id, new UpdateLessonRequest("Version deux", null, "corps2", null));

            Assert.False((await Lessons.GetVersion(Roles.User, id, 1)).Success);
        }

        [Fact]
        public async Task GetVersion_UnknownVersion_Fails()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);

            ServiceResult<LessonVersionDetail> res = await Lessons.GetVersion(Roles.Moddeur, id, 999);
            Assert.False(res.Success);
            Assert.Equal("Version introuvable.", res.Message);
        }

        [Fact]
        public async Task RestoreVersion_RequiresModder()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);
            Assert.False((await Lessons.RestoreVersion(UserId, Roles.User, id, 1)).Success);
        }

        [Fact]
        public async Task RestoreVersion_UnknownLesson_Fails()
        {
            Assert.False((await Lessons.RestoreVersion(ModderId, Roles.Moddeur, 99999, 1)).Success);
        }

        [Fact]
        public async Task RestoreVersion_UnknownVersion_Fails()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);

            ServiceResult res = await Lessons.RestoreVersion(ModderId, Roles.Moddeur, id, 999);
            Assert.False(res.Success);
            Assert.Equal("Version introuvable.", res.Message);
        }

        // ----------------------------- Traductions -----------------------------

        [Fact]
        public async Task LinkTranslation_UnknownSource_Fails()
        {
            Assert.False((await Lessons.LinkTranslation(ModderId, Roles.Moddeur, 99999,
                new LinkTranslationRequest("x"))).Success);
        }

        [Fact]
        public async Task LinkTranslation_NonContributorNonAuthor_Fails()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m, authorId: ModderId);

            // USER non-auteur -> refusé.
            ServiceResult res = await Lessons.LinkTranslation(UserId, Roles.User, id, new LinkTranslationRequest("x"));
            Assert.False(res.Success);
            Assert.Equal("Action non autorisée.", res.Message);
        }

        [Fact]
        public async Task LinkTranslation_BlankTargetSlug_Fails()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);

            Assert.False((await Lessons.LinkTranslation(ModderId, Roles.Moddeur, id,
                new LinkTranslationRequest("   "))).Success);
        }

        [Fact]
        public async Task LinkTranslation_UnknownTarget_Fails()
        {
            int m = await NewModuleAsync();
            (int id, _) = await NewLessonAsync(m);

            ServiceResult res = await Lessons.LinkTranslation(ModderId, Roles.Moddeur, id,
                new LinkTranslationRequest("ghost-slug"));
            Assert.False(res.Success);
            Assert.Equal("Mini-cours cible introuvable.", res.Message);
        }

        [Fact]
        public async Task LinkTranslation_SelfTarget_Fails()
        {
            int m = await NewModuleAsync();
            (int id, string slug) = await NewLessonAsync(m);

            ServiceResult res = await Lessons.LinkTranslation(ModderId, Roles.Moddeur, id,
                new LinkTranslationRequest(slug));
            Assert.False(res.Success);
        }

        [Fact]
        public async Task ListTranslations_BlankSlug_ReturnsNull()
        {
            Assert.Null(await Lessons.ListTranslations("   ", null, null));
        }

        [Fact]
        public async Task ListTranslations_UnknownSlug_ReturnsNull()
        {
            Assert.Null(await Lessons.ListTranslations("ghost", null, null));
        }

        [Fact]
        public async Task ListTranslations_DraftLesson_HiddenFromPublic_VisibleToModder()
        {
            int m = await NewModuleAsync();
            (_, string slug) = await NewLessonAsync(m, publish: false);

            // Public : brouillon -> null.
            Assert.Null(await Lessons.ListTranslations(slug, null, null));

            // MODDER : visible (liste, vide faute de groupe).
            IReadOnlyList<TranslationLink>? asMod = await Lessons.ListTranslations(slug, ModderId, Roles.Moddeur);
            Assert.NotNull(asMod);
            Assert.Empty(asMod!);
        }

        [Fact]
        public async Task ListTranslations_PublishedLesson_ReturnsLinkedTranslations()
        {
            int fr = await NewModuleAsync("Module FR", "fr");
            int en = await NewModuleAsync("Module EN", "en");
            (int frId, string frSlug) = await NewLessonAsync(fr, "Bonjour");
            (_, string enSlug) = await NewLessonAsync(en, "Hello");

            await Lessons.LinkTranslation(ModderId, Roles.Moddeur, frId, new LinkTranslationRequest(enSlug));

            IReadOnlyList<TranslationLink>? links = await Lessons.ListTranslations(frSlug, null, null);
            TranslationLink link = Assert.Single(links!);
            Assert.Equal(enSlug, link.Slug);
        }
    }
}
