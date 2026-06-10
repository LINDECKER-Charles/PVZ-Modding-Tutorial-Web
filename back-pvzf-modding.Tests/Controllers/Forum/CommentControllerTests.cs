using BoilerplateJWT.API_Layer.Controllers.Forum;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Forum
{
    public class CommentControllerTests
    {
        private sealed class FakeCommentService : ICommentService
        {
            public ServiceResult CreateResult = ServiceResult.Ok("created");
            public ServiceResult UpdateResult = ServiceResult.Ok("updated");
            public ServiceResult DeleteResult = ServiceResult.Ok("deleted");
            public PagedResult<CommentDto> ListResult = new(new List<CommentDto>(), 0, 20, 0);

            public (int actorId, string? role, int topicId, CreateCommentRequest req)? LastCreate;
            public (int topicId, int? userId, string? role, int limit, int offset, CommentSort sort)? LastList;

            public Task<ServiceResult> Create(int actorId, string? actorRole, int topicId, CreateCommentRequest req)
            {
                LastCreate = (actorId, actorRole, topicId, req);
                return Task.FromResult(CreateResult);
            }

            public Task<ServiceResult> Update(int actorId, string? actorRole, int commentId, UpdateCommentRequest req)
                => Task.FromResult(UpdateResult);

            public Task<ServiceResult> Delete(int actorId, string? actorRole, int commentId)
                => Task.FromResult(DeleteResult);

            public Task<PagedResult<CommentDto>> ListForTopic(int topicId, int? currentUserId, string? viewerRole, int limit, int offset, CommentSort sort = CommentSort.Top)
            {
                LastList = (topicId, currentUserId, viewerRole, limit, offset, sort);
                return Task.FromResult(ListResult);
            }
        }

        private sealed class FakeReportService : StubReportService
        {
            public ServiceResult ReportCommentResult = ServiceResult.Ok("reported");
            public override Task<ServiceResult> ReportComment(int reporterId, string? reporterRole, int commentId, string? reason)
                => Task.FromResult(ReportCommentResult);
        }

        [Fact]
        public async Task ListForTopic_ReturnsOk_AndForwardsAnonymousIdentity()
        {
            FakeCommentService svc = new();
            CommentController controller = new(svc, new FakeReportService());
            controller.WithUser(ControllerTestHelpers.Anonymous());

            IActionResult result = await controller.ListForTopic(42, 10, 5, CommentSort.Newest);

            ControllerTestHelpers.OkValue<PagedResult<CommentDto>>(result);
            Assert.Equal((42, (int?)null, (string?)null, 10, 5, CommentSort.Newest), svc.LastList);
        }

        [Fact]
        public async Task Create_Success_ReturnsOk()
        {
            FakeCommentService svc = new();
            CommentController controller = new(svc, new FakeReportService());
            controller.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));

            IActionResult result = await controller.Create(42, new CreateCommentRequest("hi", null));

            ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.Equal((3, Roles.User, 42), (svc.LastCreate!.Value.actorId, svc.LastCreate.Value.role, svc.LastCreate.Value.topicId));
        }

        [Fact]
        public async Task Create_Failure_ReturnsBadRequest()
        {
            FakeCommentService svc = new() { CreateResult = ServiceResult.Fail("no") };
            CommentController controller = new(svc, new FakeReportService());
            controller.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));

            IActionResult result = await controller.Create(42, new CreateCommentRequest("hi", null));

            ControllerTestHelpers.BadRequestValue<ServiceResult>(result);
        }

        [Fact]
        public async Task Update_Success_And_Failure()
        {
            FakeCommentService ok = new();
            CommentController c1 = new(ok, new FakeReportService());
            c1.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));
            ControllerTestHelpers.OkValue<ServiceResult>(await c1.Update(1, new UpdateCommentRequest("edit")));

            FakeCommentService fail = new() { UpdateResult = ServiceResult.Fail("x") };
            CommentController c2 = new(fail, new FakeReportService());
            c2.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await c2.Update(1, new UpdateCommentRequest("edit")));
        }

        [Fact]
        public async Task Delete_Success_And_Failure()
        {
            FakeCommentService ok = new();
            CommentController c1 = new(ok, new FakeReportService());
            c1.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.Moderateur));
            ControllerTestHelpers.OkValue<ServiceResult>(await c1.Delete(1));

            FakeCommentService fail = new() { DeleteResult = ServiceResult.Fail("x") };
            CommentController c2 = new(fail, new FakeReportService());
            c2.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await c2.Delete(1));
        }

        [Fact]
        public async Task Report_Success_And_Failure()
        {
            FakeReportService rep = new();
            CommentController c1 = new(new FakeCommentService(), rep);
            c1.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));
            ControllerTestHelpers.OkValue<ServiceResult>(await c1.Report(1, new ReportRequest("spam")));

            FakeReportService repFail = new() { ReportCommentResult = ServiceResult.Fail("x") };
            CommentController c2 = new(new FakeCommentService(), repFail);
            c2.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await c2.Report(1, new ReportRequest("spam")));
        }
    }
}
