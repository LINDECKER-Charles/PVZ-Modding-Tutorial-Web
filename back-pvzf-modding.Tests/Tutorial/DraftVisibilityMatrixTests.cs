using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Seo;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Seo;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    /// <summary>
    /// Matrice de visibilité des brouillons du tutoriel (cf. <see cref="ContentVisibility"/>) :
    /// appelant (anonyme, utilisateur, autre modder, auteur, admin) × surface (liste, détail,
    /// navigation, compteurs, progression, édition, transfert, sitemap). Seuls l'auteur et
    /// l'ADMIN+ voient un brouillon ; pour les autres il est introuvable (null / NotFound).
    /// </summary>
    public sealed class DraftVisibilityMatrixTests : TutorialTestBase
    {
        public static TheoryData<string, bool> Viewers => new()
        {
            { nameof(Anon), false },
            { nameof(AsUser), false },
            { nameof(AsOtherModder), false },
            { nameof(AsModder), true },   // auteur
            { nameof(AsAdmin), true }
        };

        private static ContentViewer Viewer(string name) => name switch
        {
            nameof(Anon) => Anon,
            nameof(AsUser) => AsUser,
            nameof(AsOtherModder) => AsOtherModder,
            nameof(AsModder) => AsModder,
            nameof(AsAdmin) => AsAdmin,
            _ => throw new ArgumentOutOfRangeException(nameof(name))
        };

        /// <summary>
        /// Module publié (1 mini-cours publié + 1 brouillon) et module brouillon (1 mini-cours
        /// publié), tous rédigés par <see cref="TutorialTestBase.ModderId"/>.
        /// </summary>
        private async Task<Fixture> SeedAsync()
        {
            string publishedSlug = (await Modules.Create(ModderId, Roles.Moddeur,
                new CreateModuleRequest("Module public", null, "fr", true))).Data!;
            string draftModuleSlug = (await Modules.Create(ModderId, Roles.Moddeur,
                new CreateModuleRequest("Module brouillon", null, "fr", false))).Data!;

            int publishedId = (await Db.Modules.SingleAsync(m => m.Slug == publishedSlug)).Id;
            int draftModuleId = (await Db.Modules.SingleAsync(m => m.Slug == draftModuleSlug)).Id;

            string publicLesson = (await Lessons.Create(ModderId, Roles.Moddeur, publishedId,
                new CreateLessonRequest("Cours public", null, true, "corps"))).Data!;
            string draftLesson = (await Lessons.Create(ModderId, Roles.Moddeur, publishedId,
                new CreateLessonRequest("Cours brouillon", null, false, "corps"))).Data!;
            string lessonInDraftModule = (await Lessons.Create(ModderId, Roles.Moddeur, draftModuleId,
                new CreateLessonRequest("Cours du module brouillon", null, true, "corps"))).Data!;

            return new Fixture(
                publishedSlug, publishedId, draftModuleSlug, draftModuleId,
                publicLesson, draftLesson, await LessonId(draftLesson), lessonInDraftModule);
        }

        private async Task<int> LessonId(string slug) => (await Db.Lessons.SingleAsync(l => l.Slug == slug)).Id;

        private sealed record Fixture(
            string PublishedModule, int PublishedModuleId,
            string DraftModule, int DraftModuleId,
            string PublicLesson, string DraftLesson, int DraftLessonId,
            string LessonInDraftModule);

        // ------------------------------- Lecture -------------------------------

        [Theory]
        [MemberData(nameof(Viewers))]
        public async Task List_WithDrafts_ShowsDraftsOnlyToAuthorAndAdmin(string viewerName, bool canSee)
        {
            Fixture f = await SeedAsync();

            IReadOnlyList<ModuleListItem> list = await Modules.ListCurriculum(
                new TutorialQuery(AllLanguages: true, IncludeDrafts: true), Viewer(viewerName));

            Assert.Equal(canSee, list.Any(m => m.Slug == f.DraftModule));
            ModuleListItem published = Assert.Single(list, m => m.Slug == f.PublishedModule);
            Assert.Equal(canSee ? 2 : 1, published.LessonCount); // compteur borné par la règle
        }

        [Theory]
        [MemberData(nameof(Viewers))]
        public async Task List_WithoutDrafts_IsPublicForEveryone(string viewerName, bool _)
        {
            Fixture f = await SeedAsync();

            IReadOnlyList<ModuleListItem> list = await Modules.ListCurriculum(
                new TutorialQuery(AllLanguages: true), Viewer(viewerName));

            ModuleListItem only = Assert.Single(list);
            Assert.Equal(f.PublishedModule, only.Slug);
            Assert.Equal(1, only.LessonCount);
        }

        [Theory]
        [MemberData(nameof(Viewers))]
        public async Task Detail_DraftModuleAndLesson_VisibleOnlyToAuthorAndAdmin(string viewerName, bool canSee)
        {
            Fixture f = await SeedAsync();
            ContentViewer viewer = Viewer(viewerName);

            // Le flag includeDrafts n'élargit jamais la règle : seul l'appelant compte.
            Assert.Equal(canSee, await Modules.GetBySlug(f.DraftModule, viewer, includeDrafts: true) != null);
            Assert.Equal(canSee, await Lessons.GetBySlug(f.DraftLesson, viewer, includeDrafts: true) != null);
            Assert.Equal(canSee, await Lessons.GetBySlug(f.LessonInDraftModule, viewer, includeDrafts: true) != null);

            // Un brouillon s'ouvre aussi sans le flag pour qui peut le voir (lien direct cliquable).
            Assert.Equal(canSee, await Modules.GetBySlug(f.DraftModule, viewer, includeDrafts: false) != null);
            Assert.Equal(canSee, await Lessons.GetBySlug(f.DraftLesson, viewer, includeDrafts: false) != null);
        }

        [Theory]
        [MemberData(nameof(Viewers))]
        public async Task PublishedModule_LessonsAndNavigation_HideThirdPartyDrafts(string viewerName, bool canSee)
        {
            Fixture f = await SeedAsync();
            ContentViewer viewer = Viewer(viewerName);

            ModuleDetail module = (await Modules.GetBySlug(f.PublishedModule, viewer, includeDrafts: true))!;
            Assert.Equal(canSee, module.Lessons.Any(l => l.Slug == f.DraftLesson));

            LessonDetail lesson = (await Lessons.GetBySlug(f.PublicLesson, viewer, includeDrafts: true))!;
            Assert.Equal(canSee ? f.DraftLesson : null, lesson.Next?.Slug);
        }

        [Fact]
        public async Task PublishedModule_WithoutDraftsFlag_ShowsPublicSequenceEvenToAuthor()
        {
            Fixture f = await SeedAsync();

            ModuleDetail module = (await Modules.GetBySlug(f.PublishedModule, AsModder, includeDrafts: false))!;
            Assert.Equal(f.PublicLesson, Assert.Single(module.Lessons).Slug);

            LessonDetail lesson = (await Lessons.GetBySlug(f.PublicLesson, AsModder, includeDrafts: false))!;
            Assert.Null(lesson.Next);
        }

        [Fact]
        public async Task ByAuthor_PublicProfile_NeverExposesDrafts()
        {
            Fixture f = await SeedAsync();

            ModuleListItem only = Assert.Single(await Modules.ListByAuthor("modder"));
            Assert.Equal(f.PublishedModule, only.Slug);
            Assert.Equal(1, only.LessonCount);
        }

        [Theory]
        [MemberData(nameof(Viewers))]
        public async Task Progress_OnDraftLesson_OnlyForAuthorAndAdmin(string viewerName, bool canSee)
        {
            Fixture f = await SeedAsync();
            ContentViewer viewer = Viewer(viewerName);
            if (viewer.UserId is not int userId)
                return; // la progression exige un compte

            ServiceResult set = await Progress.Set(userId, viewer.Role, f.DraftLessonId, LessonProgressState.Done);
            Assert.Equal(canSee, set.Success);
            if (!canSee)
                Assert.Equal(ServiceErrorKind.NotFound, set.ErrorKind);
        }

        [Fact]
        public async Task Progress_LessonBackToDraft_DisappearsForOthers()
        {
            Fixture f = await SeedAsync();
            int publicId = await LessonId(f.PublicLesson);
            await Progress.Set(UserId, Roles.User, publicId, LessonProgressState.Done);

            Lesson lesson = await Db.Lessons.SingleAsync(l => l.Id == publicId);
            lesson.Status = ContentStatus.Draft;
            await Db.SaveChangesAsync();

            Assert.Empty(await Progress.GetForUser(UserId, Roles.User));
        }

        // ------------------------------- Écriture -------------------------------

        public static TheoryData<string, bool> Contributors => new()
        {
            { nameof(AsOtherModder), false },
            { nameof(AsModder), true },
            { nameof(AsAdmin), true }
        };

        [Theory]
        [MemberData(nameof(Contributors))]
        public async Task Edit_Draft_OnlyAuthorAndAdmin_ElseNotFound(string viewerName, bool canEdit)
        {
            Fixture f = await SeedAsync();
            ContentViewer viewer = Viewer(viewerName);
            int actorId = viewer.UserId!.Value;

            ServiceResult lesson = await Lessons.Update(actorId, viewer.Role, f.DraftLessonId,
                new UpdateLessonRequest("Titre modifié", null, null, null));
            ServiceResult module = await Modules.Update(actorId, viewer.Role, f.DraftModuleId,
                new UpdateModuleRequest("Titre modifié", null, null));
            ServiceResult<string> addLesson = await Lessons.Create(actorId, viewer.Role, f.DraftModuleId,
                new CreateLessonRequest("Intrus", null, false, "x"));

            foreach (ServiceErrorKind kind in new[] { lesson.ErrorKind, module.ErrorKind, addLesson.ErrorKind })
                Assert.Equal(canEdit ? ServiceErrorKind.None : ServiceErrorKind.NotFound, kind);
            Assert.Equal(canEdit, lesson.Success && module.Success && addLesson.Success);
        }

        [Fact]
        public async Task Edit_PublishedContent_StaysCollaborativeForModders()
        {
            Fixture f = await SeedAsync();
            int publicId = await LessonId(f.PublicLesson);

            ServiceResult res = await Lessons.Update(OtherModderId, Roles.Moddeur, publicId,
                new UpdateLessonRequest("Correction d'un pair", null, null, null));

            Assert.True(res.Success);
        }

        [Fact]
        public async Task Reorder_WithThirdPartyDraft_IsNotFound()
        {
            Fixture f = await SeedAsync();
            int publicId = await LessonId(f.PublicLesson);

            ServiceResult res = await Lessons.Reorder(OtherModderId, Roles.Moddeur, f.PublishedModuleId,
                new ReorderRequest(new[] { f.DraftLessonId, publicId }));

            Assert.Equal(ServiceErrorKind.NotFound, res.ErrorKind);
        }

        [Fact]
        public async Task Versions_OfThirdPartyDraft_AreNotFound()
        {
            Fixture f = await SeedAsync();

            var versions = await Lessons.GetVersions(AsOtherModder, f.DraftLessonId);
            var version = await Lessons.GetVersion(AsOtherModder, f.DraftLessonId, 1);
            ServiceResult restore = await Lessons.RestoreVersion(OtherModderId, Roles.Moddeur, f.DraftLessonId, 1);

            Assert.Equal(ServiceErrorKind.NotFound, versions.ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, version.ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, restore.ErrorKind);
            Assert.True((await Lessons.GetVersions(AsModder, f.DraftLessonId)).Success);
        }

        [Fact]
        public async Task Discussion_OnDraftLesson_IsNeverOpened()
        {
            Fixture f = await SeedAsync();

            ServiceResult<string> thirdParty = await Lessons.CreateDiscussion(UserId, Roles.User, f.DraftLessonId);
            ServiceResult<string> author = await Lessons.CreateDiscussion(ModderId, Roles.Moddeur, f.DraftLessonId);

            Assert.Equal(ServiceErrorKind.NotFound, thirdParty.ErrorKind);
            Assert.False(author.Success); // pas de topic public citant un brouillon
            Assert.Empty(Db.Topics);
        }

        // ------------------------------- Sitemap -------------------------------

        [Fact]
        public async Task Sitemap_NeverListsDrafts()
        {
            Fixture f = await SeedAsync();

            IReadOnlyList<SitemapInventoryItem> inventory = await new SeoInventoryService(Db).GetInventory();

            Assert.Contains(inventory, i => i.Slug == f.PublishedModule);
            Assert.Contains(inventory, i => i.Slug == f.PublicLesson);
            Assert.DoesNotContain(inventory, i => i.Slug == f.DraftModule);
            Assert.DoesNotContain(inventory, i => i.Slug == f.DraftLesson);
            Assert.DoesNotContain(inventory, i => i.Slug == f.LessonInDraftModule);
        }
    }
}
