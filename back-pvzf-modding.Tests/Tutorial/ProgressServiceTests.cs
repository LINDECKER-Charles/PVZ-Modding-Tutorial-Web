using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Tutorial
{
    public class ProgressServiceTests : TutorialTestBase
    {
        private async Task<int> NewModuleAsync(string title = "Module", string lang = "fr")
        {
            await Modules.Create(ModderId, Roles.Moddeur, new CreateModuleRequest(title, null, lang, true));
            return (await Db.Modules.OrderByDescending(m => m.Id).FirstAsync()).Id;
        }

        private async Task<int> NewLessonAsync(int moduleId, string title = "Cours")
        {
            await Lessons.Create(ModderId, Roles.Moddeur, moduleId,
                new CreateLessonRequest(Title: title, Summary: null, Publish: true, BodyMarkdown: "corps"));
            return (await Db.Lessons.OrderByDescending(l => l.Id).FirstAsync()).Id;
        }

        [Fact]
        public async Task Set_UnknownLesson_Fails()
        {
            ServiceResult res = await Progress.Set(UserId, Roles.User, 999, LessonProgressState.Seen);

            Assert.False(res.Success);
            Assert.Equal(0, await Db.LessonProgresses.CountAsync());
        }

        [Fact]
        public async Task Set_Insert_CreatesSingleRow()
        {
            int moduleId = await NewModuleAsync();
            int lessonId = await NewLessonAsync(moduleId);

            ServiceResult res = await Progress.Set(UserId, Roles.User, lessonId, LessonProgressState.Seen);

            Assert.True(res.Success);
            LessonProgress row = await Db.LessonProgresses.SingleAsync();
            Assert.Equal(LessonProgressState.Seen, row.State);
            Assert.Equal(UserId, row.UserId);
            Assert.Equal(lessonId, row.LessonId);
        }

        [Fact]
        public async Task Set_Twice_UpsertsInPlace()
        {
            int moduleId = await NewModuleAsync();
            int lessonId = await NewLessonAsync(moduleId);

            await Progress.Set(UserId, Roles.User, lessonId, LessonProgressState.Seen);
            DateTime firstStamp = (await Db.LessonProgresses.SingleAsync()).UpdatedAt;

            await Progress.Set(UserId, Roles.User, lessonId, LessonProgressState.Done);

            LessonProgress row = await Db.LessonProgresses.SingleAsync();
            Assert.Equal(LessonProgressState.Done, row.State);
            Assert.True(row.UpdatedAt >= firstStamp);
            Assert.Equal(1, await Db.LessonProgresses.CountAsync());
        }

        [Fact]
        public async Task GetForUser_ScopedByModuleSlug()
        {
            int m1 = await NewModuleAsync("Module 1");
            int m2 = await NewModuleAsync("Module 2");
            int l1 = await NewLessonAsync(m1, "Cours A");
            int l2 = await NewLessonAsync(m2, "Cours B");

            await Progress.Set(UserId, Roles.User, l1, LessonProgressState.Done);
            await Progress.Set(UserId, Roles.User, l2, LessonProgressState.Seen);

            string m1Slug = (await Db.Modules.SingleAsync(m => m.Id == m1)).Slug;

            var all = await Progress.GetForUser(UserId, Roles.User);
            var scoped = await Progress.GetForUser(UserId, Roles.User, m1Slug);

            Assert.Equal(2, all.Count);
            Assert.Single(scoped);
            Assert.Equal(l1, scoped[0].LessonId);
            Assert.Equal(LessonProgressState.Done, scoped[0].State);
        }

        [Fact]
        public async Task GetForUser_IsolatedPerUser()
        {
            int moduleId = await NewModuleAsync();
            int lessonId = await NewLessonAsync(moduleId);

            await Progress.Set(UserId, Roles.User, lessonId, LessonProgressState.Done);

            Assert.Empty(await Progress.GetForUser(AdminId, Roles.Admin));
        }

        [Fact]
        public async Task Clear_RemovesRow_AndIsIdempotent()
        {
            int moduleId = await NewModuleAsync();
            int lessonId = await NewLessonAsync(moduleId);
            await Progress.Set(UserId, Roles.User, lessonId, LessonProgressState.Seen);

            ServiceResult first = await Progress.Clear(UserId, lessonId);
            ServiceResult second = await Progress.Clear(UserId, lessonId);

            Assert.True(first.Success);
            Assert.True(second.Success);
            Assert.Equal(0, await Db.LessonProgresses.CountAsync());
        }
    }
}
