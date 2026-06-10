using BoilerplateJWT.API_Layer.Controllers.Forum;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Forum
{
    public class ForumCategoryControllerTests
    {
        private sealed class FakeCategoryService : ICategoryService
        {
            public List<CategoryDto> Categories = new() { new CategoryDto(1, "general", "Général", null, 0) };
            public List<TagDto> Tags = new() { new TagDto(1, "tag", "Tag") };
            public ServiceResult Result = ServiceResult.Ok("ok");
            public int? LastActorId;

            public Task<List<CategoryDto>> List() => Task.FromResult(Categories);
            public Task<ServiceResult> Create(int actorId, CreateCategoryRequest req) { LastActorId = actorId; return Task.FromResult(Result); }
            public Task<ServiceResult> Update(int actorId, int id, UpdateCategoryRequest req) { LastActorId = actorId; return Task.FromResult(Result); }
            public Task<ServiceResult> Delete(int actorId, int id) { LastActorId = actorId; return Task.FromResult(Result); }
            public Task<List<TagDto>> ListTags() => Task.FromResult(Tags);
            public Task<ServiceResult> CreateTag(int actorId, CreateTagRequest req) { LastActorId = actorId; return Task.FromResult(Result); }
            public Task<ServiceResult> DeleteTag(int actorId, int id) { LastActorId = actorId; return Task.FromResult(Result); }
        }

        private static ForumCategoryController Make(FakeCategoryService svc, int actorId = 2, string role = Roles.Admin)
        {
            ForumCategoryController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(actorId, role));
            return controller;
        }

        [Fact]
        public async Task List_ReturnsOk()
        {
            FakeCategoryService svc = new();
            IActionResult result = await Make(svc).List();
            List<CategoryDto> body = ControllerTestHelpers.OkValue<List<CategoryDto>>(result);
            Assert.Single(body);
        }

        [Fact]
        public async Task ListTags_ReturnsOk()
        {
            FakeCategoryService svc = new();
            IActionResult result = await Make(svc).ListTags();
            ControllerTestHelpers.OkValue<List<TagDto>>(result);
        }

        [Fact]
        public async Task Create_Success_ForwardsActorId()
        {
            FakeCategoryService svc = new();
            IActionResult result = await Make(svc, actorId: 99).Create(new CreateCategoryRequest("n", null, 0));
            ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.Equal(99, svc.LastActorId);
        }

        [Fact]
        public async Task Create_Failure_ReturnsBadRequest()
        {
            FakeCategoryService svc = new() { Result = ServiceResult.Fail("no") };
            IActionResult result = await Make(svc).Create(new CreateCategoryRequest("n", null, 0));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(result);
        }

        [Fact]
        public async Task Update_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeCategoryService()).Update(1, new UpdateCategoryRequest("n", null, 1)));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(new FakeCategoryService { Result = ServiceResult.Fail("x") }).Update(1, new UpdateCategoryRequest("n", null, 1)));
        }

        [Fact]
        public async Task Delete_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeCategoryService()).Delete(1));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(new FakeCategoryService { Result = ServiceResult.Fail("x") }).Delete(1));
        }

        [Fact]
        public async Task CreateTag_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeCategoryService()).CreateTag(new CreateTagRequest("t")));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(new FakeCategoryService { Result = ServiceResult.Fail("x") }).CreateTag(new CreateTagRequest("t")));
        }

        [Fact]
        public async Task DeleteTag_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeCategoryService()).DeleteTag(1));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(new FakeCategoryService { Result = ServiceResult.Fail("x") }).DeleteTag(1));
        }
    }
}
