using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    public class ModuleServiceTests : TutorialTestBase
    {
        // --- Create / rôle ---

        [Fact]
        public async Task Create_AsUser_IsRejected()
        {
            ServiceResult<string> res = await Modules.Create(
                UserId, Roles.User, new CreateModuleRequest("Prise en main", null, "fr", true));

            Assert.False(res.Success);
            Assert.Equal(0, await Db.Modules.CountAsync());
        }

        [Fact]
        public async Task Create_AsModder_GeneratesSlug_AndDefaultsToDraft()
        {
            ServiceResult<string> res = await Modules.Create(
                ModderId, Roles.Moddeur, new CreateModuleRequest("Prise en main", "Résumé", "fr", false));

            Assert.True(res.Success);
            Assert.Equal("prise-en-main", res.Data);

            Module module = await Db.Modules.SingleAsync();
            Assert.Equal(ContentStatus.Draft, module.Status);
            Assert.Equal("fr", module.Language);
            Assert.Equal(0, module.Order);
        }

        [Fact]
        public async Task Create_WithPublish_PublishesImmediately()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Scripting Lua", null, "fr", true));

            Module module = await Db.Modules.SingleAsync();
            Assert.Equal(ContentStatus.Published, module.Status);
        }

        [Theory]
        [InlineData("ab")]              // trop court
        [InlineData("")]               // vide
        public async Task Create_WithInvalidTitle_IsRejected(string title)
        {
            ServiceResult<string> res = await Modules.Create(
                ModderId, Roles.Moddeur, new CreateModuleRequest(title, null, "fr", true));

            Assert.False(res.Success);
        }

        [Theory]
        [InlineData("fr", "fr")]
        [InlineData("FR", "fr")]        // casse normalisée
        [InlineData("xx", "en")]        // non supportée -> repli
        [InlineData(null, "en")]        // absente -> repli
        public async Task Create_NormalizesLanguage(string? input, string expected)
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module langue", null, input, true));

            Module module = await Db.Modules.SingleAsync();
            Assert.Equal(expected, module.Language);
        }

        [Fact]
        public async Task Create_AssignsIncrementingOrder_PerLanguage()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module FR 1", null, "fr", true));
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module FR 2", null, "fr", true));
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module EN 1", null, "en", true));

            int[] frOrders = await Db.Modules.Where(m => m.Language == "fr").OrderBy(m => m.Order)
                .Select(m => m.Order).ToArrayAsync();
            int enOrder = await Db.Modules.Where(m => m.Language == "en").Select(m => m.Order).SingleAsync();

            Assert.Equal(new[] { 0, 1 }, frOrders);
            Assert.Equal(0, enOrder);   // scope par langue : l'ordre EN repart de 0
        }

        [Fact]
        public async Task Create_WithDuplicateTitle_ProducesDistinctSlugs()
        {
            ServiceResult<string> a = await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Doublon", null, "fr", true));
            ServiceResult<string> b = await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Doublon", null, "fr", true));

            Assert.NotEqual(a.Data, b.Data);
        }

        // --- Update ---

        [Fact]
        public async Task Update_AsUser_IsRejected()
        {
            string slug = (await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module", null, "fr", false))).Data!;
            int id = (await Db.Modules.SingleAsync(m => m.Slug == slug)).Id;

            ServiceResult res = await Modules.Update(UserId, Roles.User, id, new UpdateModuleRequest("Nouveau", null, null));
            Assert.False(res.Success);
        }

        [Fact]
        public async Task Update_CanPublishDraft()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module", null, "fr", false));
            Module module = await Db.Modules.SingleAsync();

            ServiceResult res = await Modules.Update(ModderId, Roles.Moddeur, module.Id,
                new UpdateModuleRequest(null, null, ContentStatus.Published));

            Assert.True(res.Success);
            Assert.Equal(ContentStatus.Published, (await Db.Modules.SingleAsync()).Status);
        }

        [Fact]
        public async Task Update_UnknownModule_Fails()
        {
            ServiceResult res = await Modules.Update(ModderId, Roles.Moddeur, 999, new UpdateModuleRequest("X", null, null));
            Assert.False(res.Success);
        }

        [Fact]
        public async Task Update_ChangesLanguage_AndCascadesToAllLessons()
        {
            string slug = (await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module", null, "fr", false))).Data!;
            int moduleId = (await Db.Modules.SingleAsync(m => m.Slug == slug)).Id;

            await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Un", Summary: null, Publish: true, BodyMarkdown: "corps"));
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Deux", Summary: null, Publish: false, BodyMarkdown: "corps"));
            Assert.True(await Db.Lessons.AllAsync(l => l.Language == "fr"));

            ServiceResult res = await Modules.Update(ModderId, Roles.Moddeur, moduleId,
                new UpdateModuleRequest(null, null, null, Language: "en"));

            Assert.True(res.Success, res.Message);
            Assert.Equal("en", (await Db.Modules.SingleAsync(m => m.Id == moduleId)).Language);
            Assert.True(await Db.Lessons.Where(l => l.ModuleId == moduleId).AllAsync(l => l.Language == "en"));
        }

        [Fact]
        public async Task Update_SameLanguage_LeavesLessonsUntouched()
        {
            string slug = (await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module", null, "fr", false))).Data!;
            int moduleId = (await Db.Modules.SingleAsync(m => m.Slug == slug)).Id;
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Un", Summary: null, Publish: true, BodyMarkdown: "corps"));

            ServiceResult res = await Modules.Update(ModderId, Roles.Moddeur, moduleId,
                new UpdateModuleRequest(null, null, null, Language: "FR"));

            Assert.True(res.Success, res.Message);
            Assert.Equal("fr", (await Db.Modules.SingleAsync(m => m.Id == moduleId)).Language);
            Assert.True(await Db.Lessons.Where(l => l.ModuleId == moduleId).AllAsync(l => l.Language == "fr"));
        }

        // --- Delete (ADMIN+) ---

        [Fact]
        public async Task Delete_AsModder_IsRejected()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module", null, "fr", true));
            int id = (await Db.Modules.SingleAsync()).Id;

            ServiceResult res = await Modules.Delete(ModderId, Roles.Moddeur, id);

            Assert.False(res.Success);
            Assert.Equal(1, await Db.Modules.CountAsync());
        }

        [Fact]
        public async Task Delete_AsAdmin_RemovesModuleAndLessons()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module", null, "fr", true));
            Module module = await Db.Modules.SingleAsync();
            await Lessons.Create(ModderId, Roles.Moddeur, module.Id,
                new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "corps"));

            ServiceResult res = await Modules.Delete(AdminId, Roles.Admin, module.Id);

            Assert.True(res.Success);
            Assert.Equal(0, await Db.Modules.CountAsync());
        }

        // --- Reorder ---

        [Fact]
        public async Task Reorder_RewritesPositions()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module A", null, "fr", true));
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module B", null, "fr", true));
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module C", null, "fr", true));

            List<int> ids = await Db.Modules.OrderBy(m => m.Order).Select(m => m.Id).ToListAsync();
            List<int> reversed = Enumerable.Reverse(ids).ToList();

            ServiceResult res = await Modules.Reorder(ModderId, Roles.Moddeur, new ReorderRequest(reversed));

            Assert.True(res.Success);
            List<int> after = await Db.Modules.OrderBy(m => m.Order).Select(m => m.Id).ToListAsync();
            Assert.Equal(reversed, after);
        }

        [Fact]
        public async Task Reorder_WithUnknownId_Fails()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module A", null, "fr", true));
            int id = (await Db.Modules.SingleAsync()).Id;

            ServiceResult res = await Modules.Reorder(ModderId, Roles.Moddeur, new ReorderRequest(new[] { id, 9999 }));
            Assert.False(res.Success);
        }

        // --- Lecture (curriculum / slug) ---

        [Fact]
        public async Task ListCurriculum_Anonymous_ShowsOnlyPublishedInLanguage()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("FR publié", null, "fr", true));
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("FR brouillon", null, "fr", false));
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("EN publié", null, "en", true));

            IReadOnlyList<ModuleListItem> fr = await Modules.ListCurriculum(new TutorialQuery(Language: "fr"), Anon);

            ModuleListItem only = Assert.Single(fr);
            Assert.Equal("FR publié", only.Title);
        }

        [Fact]
        public async Task ListCurriculum_AllLanguages_IgnoresLanguageFilter()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module FR", null, "fr", true));
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module EN", null, "en", true));

            IReadOnlyList<ModuleListItem> all = await Modules.ListCurriculum(
                new TutorialQuery(AllLanguages: true), Anon);

            Assert.Equal(2, all.Count);
        }

        [Fact]
        public async Task ListCurriculum_IncludeDrafts_OnlyAuthorAndAdminSeeDraft()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Publié", null, "fr", true));
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Brouillon", null, "fr", false));

            TutorialQuery withDrafts = new(Language: "fr", IncludeDrafts: true);

            Assert.Single(await Modules.ListCurriculum(withDrafts, AsUser));         // USER : publié seul
            Assert.Single(await Modules.ListCurriculum(withDrafts, AsOtherModder));  // autre modder : publié seul
            Assert.Equal(2, (await Modules.ListCurriculum(withDrafts, AsModder)).Count); // auteur
            Assert.Equal(2, (await Modules.ListCurriculum(withDrafts, AsAdmin)).Count);  // admin
        }

        [Fact]
        public async Task ListCurriculum_LessonCount_OnlyCountsPublishedForPublic()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module", null, "fr", true));
            Module module = await Db.Modules.SingleAsync();
            await Lessons.Create(ModderId, Roles.Moddeur, module.Id, new CreateLessonRequest(Title: "Pub", Summary: null, Publish: true, BodyMarkdown: "x"));
            await Lessons.Create(ModderId, Roles.Moddeur, module.Id, new CreateLessonRequest(Title: "Draft", Summary: null, Publish: false, BodyMarkdown: "x"));

            ModuleListItem item = Assert.Single(await Modules.ListCurriculum(new TutorialQuery(Language: "fr"), Anon));
            Assert.Equal(1, item.LessonCount);
        }

        [Fact]
        public async Task GetBySlug_Draft_HiddenFromPublic_VisibleToModderPreview()
        {
            string slug = (await Modules.Create(ModderId, Roles.Moddeur,
                new CreateModuleRequest("Brouillon", null, "fr", false))).Data!;

            Assert.Null(await Modules.GetBySlug(slug, Anon, includeDrafts: false));
            Assert.Null(await Modules.GetBySlug(slug, AsUser, includeDrafts: true));
            Assert.NotNull(await Modules.GetBySlug(slug, AsModder, includeDrafts: true));
        }

        [Fact]
        public async Task GetBySlug_Published_ReturnsOrderedPublishedLessons()
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module", null, "fr", true));
            Module module = await Db.Modules.SingleAsync();
            await Lessons.Create(ModderId, Roles.Moddeur, module.Id, new CreateLessonRequest(Title: "Cours 1", Summary: null, Publish: true, BodyMarkdown: "x"));
            await Lessons.Create(ModderId, Roles.Moddeur, module.Id, new CreateLessonRequest(Title: "Cours 2", Summary: null, Publish: false, BodyMarkdown: "x"));

            ModuleDetail? detail = await Modules.GetBySlug(module.Slug, Anon, includeDrafts: false);

            Assert.NotNull(detail);
            LessonListItem only = Assert.Single(detail!.Lessons);
            Assert.Equal("Cours 1", only.Title);
        }
    }
}
