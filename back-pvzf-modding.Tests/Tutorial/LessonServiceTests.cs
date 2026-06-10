using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    public class LessonServiceTests : TutorialTestBase
    {
        private async Task<int> NewPublishedModuleAsync(string title = "Module", string lang = "fr")
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest(title, null, lang, true));
            return (await Db.Modules.OrderByDescending(m => m.Id).FirstAsync()).Id;
        }

        // --- Create / rôle ---

        [Fact]
        public async Task Create_AsUser_IsRejected()
        {
            int moduleId = await NewPublishedModuleAsync();

            ServiceResult<string> res = await Lessons.Create(
                UserId, Roles.User, moduleId, new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "corps"));

            Assert.False(res.Success);
            Assert.Equal(0, await Db.Lessons.CountAsync());
        }

        [Fact]
        public async Task Create_UnknownModule_Fails()
        {
            ServiceResult<string> res = await Lessons.Create(
                ModderId, Roles.Moddeur, 999, new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "corps"));

            Assert.False(res.Success);
        }

        [Fact]
        public async Task Create_EmptyBody_IsRejected()
        {
            int moduleId = await NewPublishedModuleAsync();

            ServiceResult<string> res = await Lessons.Create(
                ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "   "));

            Assert.False(res.Success);
        }

        [Fact]
        public async Task Create_ComputesReadingMinutes_AndIncrementingOrder()
        {
            int moduleId = await NewPublishedModuleAsync();
            string body = string.Join(' ', Enumerable.Repeat("mot", 400)); // 400 mots / 200 = 2 min

            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours 1", Summary: null, Publish: true, BodyMarkdown: body));
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours 2", Summary: null, Publish: true, BodyMarkdown: "court"));

            List<Lesson> lessons = await Db.Lessons.OrderBy(l => l.Order).ToListAsync();
            Assert.Equal(new[] { 0, 1 }, lessons.Select(l => l.Order).ToArray());
            Assert.Equal(2, lessons[0].ReadingMinutes);
            Assert.Equal(1, lessons[1].ReadingMinutes); // plancher à 1 min
        }

        [Fact]
        public async Task Create_OrderIsScopedPerModule()
        {
            int m1 = await NewPublishedModuleAsync("Module 1");
            int m2 = await NewPublishedModuleAsync("Module 2");

            await Lessons.Create(ModderId, Roles.Moddeur, m1, new CreateLessonRequest(Title: "Cours A", Summary: null, Publish: true, BodyMarkdown: "x"));
            await Lessons.Create(ModderId, Roles.Moddeur, m2, new CreateLessonRequest(Title: "Cours B", Summary: null, Publish: true, BodyMarkdown: "x"));

            int orderInM2 = (await Db.Lessons.SingleAsync(l => l.ModuleId == m2)).Order;
            Assert.Equal(0, orderInM2);
        }

        // --- Update ---

        [Fact]
        public async Task Update_BodyRecomputesReadingMinutes()
        {
            int moduleId = await NewPublishedModuleAsync();
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "court"));
            Lesson lesson = await Db.Lessons.SingleAsync();

            string longBody = string.Join(' ', Enumerable.Repeat("mot", 600)); // 3 min
            await Lessons.Update(ModderId, Roles.Moddeur, lesson.Id,
                new UpdateLessonRequest(null, null, longBody, null));

            Assert.Equal(3, (await Db.Lessons.SingleAsync()).ReadingMinutes);
        }

        [Fact]
        public async Task Update_AsUser_IsRejected()
        {
            int moduleId = await NewPublishedModuleAsync();
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "x"));
            int id = (await Db.Lessons.SingleAsync()).Id;

            ServiceResult res = await Lessons.Update(UserId, Roles.User, id,
                new UpdateLessonRequest("Nouveau", null, null, null));
            Assert.False(res.Success);
        }

        // --- Delete (ADMIN+) ---

        [Fact]
        public async Task Delete_AsModder_IsRejected_AdminSucceeds()
        {
            int moduleId = await NewPublishedModuleAsync();
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "x"));
            int id = (await Db.Lessons.SingleAsync()).Id;

            Assert.False((await Lessons.Delete(ModderId, Roles.Moddeur, id)).Success);
            Assert.Equal(1, await Db.Lessons.CountAsync());

            Assert.True((await Lessons.Delete(AdminId, Roles.Admin, id)).Success);
            Assert.Equal(0, await Db.Lessons.CountAsync());
        }

        // --- Reorder ---

        [Fact]
        public async Task Reorder_WithinModule_RewritesPositions()
        {
            int moduleId = await NewPublishedModuleAsync();
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours A", Summary: null, Publish: true, BodyMarkdown: "x"));
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours B", Summary: null, Publish: true, BodyMarkdown: "x"));

            List<int> ids = await Db.Lessons.OrderBy(l => l.Order).Select(l => l.Id).ToListAsync();
            List<int> reversed = Enumerable.Reverse(ids).ToList();

            ServiceResult res = await Lessons.Reorder(ModderId, Roles.Moddeur, moduleId, new ReorderRequest(reversed));

            Assert.True(res.Success);
            Assert.Equal(reversed, await Db.Lessons.OrderBy(l => l.Order).Select(l => l.Id).ToListAsync());
        }

        [Fact]
        public async Task Reorder_LessonFromOtherModule_Fails()
        {
            int m1 = await NewPublishedModuleAsync("Module 1");
            int m2 = await NewPublishedModuleAsync("Module 2");
            await Lessons.Create(ModderId, Roles.Moddeur, m1, new CreateLessonRequest(Title: "Cours A", Summary: null, Publish: true, BodyMarkdown: "x"));
            await Lessons.Create(ModderId, Roles.Moddeur, m2, new CreateLessonRequest(Title: "Cours B", Summary: null, Publish: true, BodyMarkdown: "x"));

            int lessonOfM2 = (await Db.Lessons.SingleAsync(l => l.ModuleId == m2)).Id;

            // On tente de réordonner ce mini-cours sous m1 : il n'y appartient pas.
            ServiceResult res = await Lessons.Reorder(ModderId, Roles.Moddeur, m1, new ReorderRequest(new[] { lessonOfM2 }));
            Assert.False(res.Success);
        }

        // --- GetBySlug + navigation ---

        [Fact]
        public async Task GetBySlug_BuildsPreviousNextAmongPublished()
        {
            int moduleId = await NewPublishedModuleAsync();
            string s1 = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours 1", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;
            string s2 = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours 2", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;
            string s3 = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours 3", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;

            LessonDetail? middle = await Lessons.GetBySlug(s2, null, includeDrafts: false);

            Assert.NotNull(middle);
            Assert.Equal(s1, middle!.Previous?.Slug);
            Assert.Equal(s3, middle.Next?.Slug);

            LessonDetail? first = await Lessons.GetBySlug(s1, null, false);
            Assert.Null(first!.Previous);
            Assert.Equal(s2, first.Next?.Slug);
        }

        [Fact]
        public async Task GetBySlug_Navigation_SkipsDraftsForPublic()
        {
            int moduleId = await NewPublishedModuleAsync();
            string s1 = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours 1", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Draft", Summary: null, Publish: false, BodyMarkdown: "x"));
            string s3 = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId, new CreateLessonRequest(Title: "Cours 3", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;

            LessonDetail? first = await Lessons.GetBySlug(s1, null, false);

            // Le brouillon intercalé est ignoré : suivant = L3.
            Assert.Equal(s3, first!.Next?.Slug);
        }

        [Fact]
        public async Task GetBySlug_DraftLesson_HiddenFromPublic_VisibleToModder()
        {
            int moduleId = await NewPublishedModuleAsync();
            string slug = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Brouillon", Summary: null, Publish: false, BodyMarkdown: "x"))).Data!;

            Assert.Null(await Lessons.GetBySlug(slug, null, includeDrafts: false));
            Assert.NotNull(await Lessons.GetBySlug(slug, Roles.Moddeur, includeDrafts: true));
        }

        [Fact]
        public async Task GetBySlug_LessonInUnpublishedModule_HiddenFromPublic()
        {
            // Module brouillon + mini-cours publié : invisible au public car le module ne l'est pas.
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest("Module draft", null, "fr", false));
            int moduleId = (await Db.Modules.OrderByDescending(m => m.Id).FirstAsync()).Id;
            string slug = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;

            Assert.Null(await Lessons.GetBySlug(slug, null, includeDrafts: false));
        }

        [Fact]
        public async Task GetBySlug_ExposesModuleSlugAndLanguage()
        {
            int moduleId = await NewPublishedModuleAsync("Mon module", "fr");
            string moduleSlug = (await Db.Modules.SingleAsync(m => m.Id == moduleId)).Slug;
            string slug = (await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: "Cours", Summary: null, Publish: true, BodyMarkdown: "x"))).Data!;

            LessonDetail? detail = await Lessons.GetBySlug(slug, null, false);

            Assert.Equal(moduleSlug, detail!.ModuleSlug);
            Assert.Equal("fr", detail.Language);
        }
    }
}
