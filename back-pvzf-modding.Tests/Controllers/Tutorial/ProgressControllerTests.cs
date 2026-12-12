using BoilerplateJWT.API_Layer.Controllers.Tutorial;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Tutorial
{
    public class ProgressControllerTests
    {
        private sealed class FakeProgressService : IProgressService
        {
            public ServiceResult SetResult = ServiceResult.Ok("ok");
            public ServiceResult ClearResult = ServiceResult.Ok("ok");
            public IReadOnlyList<LessonProgressItem> Items = new List<LessonProgressItem> { new(1, LessonProgressState.Done) };
            public (int userId, int lessonId, LessonProgressState state)? LastSet;
            public string? LastModuleSlug;

            public Task<IReadOnlyList<LessonProgressItem>> GetForUser(int userId, string? userRole, string? moduleSlug = null)
            {
                LastModuleSlug = moduleSlug;
                return Task.FromResult(Items);
            }

            public Task<ServiceResult> Set(int userId, string? userRole, int lessonId, LessonProgressState state)
            {
                LastSet = (userId, lessonId, state);
                return Task.FromResult(SetResult);
            }

            public Task<ServiceResult> Clear(int userId, int lessonId) => Task.FromResult(ClearResult);
        }

        private static ProgressController Make(FakeProgressService svc, int userId = 3)
        {
            ProgressController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, Roles.User));
            return controller;
        }

        [Fact]
        public async Task GetForUser_ReturnsOk_ForwardsModuleSlug()
        {
            FakeProgressService svc = new();
            IActionResult result = await Make(svc).GetForUser("intro");
            ControllerTestHelpers.OkValue<List<LessonProgressItem>>(result);
            Assert.Equal("intro", svc.LastModuleSlug);
        }

        [Fact]
        public async Task Set_Success_ReturnsOk_AndForwardsState()
        {
            FakeProgressService svc = new();
            IActionResult result = await Make(svc, 7).Set(42, new SetLessonProgressRequest(LessonProgressState.Seen));
            ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.Equal((7, 42, LessonProgressState.Seen), svc.LastSet);
        }

        [Fact]
        public async Task Set_Failure_ReturnsNotFound()
        {
            FakeProgressService svc = new() { SetResult = ServiceResult.Fail("x") };
            IActionResult result = await Make(svc).Set(42, new SetLessonProgressRequest(LessonProgressState.Done));
            Assert.IsType<NotFoundObjectResult>(result);
        }

        [Fact]
        public async Task Complete_Success_SetsDone()
        {
            FakeProgressService svc = new();
            IActionResult result = await Make(svc).Complete(42);
            ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.Equal(LessonProgressState.Done, svc.LastSet!.Value.state);
        }

        [Fact]
        public async Task Complete_Failure_ReturnsNotFound()
        {
            FakeProgressService svc = new() { SetResult = ServiceResult.Fail("x") };
            Assert.IsType<NotFoundObjectResult>(await Make(svc).Complete(42));
        }

        [Fact]
        public async Task Clear_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeProgressService()).Clear(42));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(new FakeProgressService { ClearResult = ServiceResult.Fail("x") }).Clear(42));
        }
    }
}
