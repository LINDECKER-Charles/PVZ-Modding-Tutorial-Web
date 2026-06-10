using BoilerplateJWT.API_Layer.Controllers.Forum;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Forum
{
    public class ReactionControllerTests
    {
        private sealed class FakeReactionService : IReactionService
        {
            public ServiceResult ToggleResult = ServiceResult.Ok("ok");
            public (int userId, string? role, ToggleReactionRequest req)? LastToggle;

            public Task<ServiceResult> Toggle(int userId, string? userRole, ToggleReactionRequest req)
            {
                LastToggle = (userId, userRole, req);
                return Task.FromResult(ToggleResult);
            }

            public Task<List<ReactionSummary>> SummaryFor(ReactionTarget target, int targetId, int? currentUserId)
                => Task.FromResult(new List<ReactionSummary>());
        }

        private static ToggleReactionRequest Req() => new(ReactionTarget.Topic, 1, ReactionType.Heart);

        [Fact]
        public async Task Toggle_Success_ReturnsOk_AndForwardsIdentity()
        {
            FakeReactionService svc = new();
            ReactionController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(7, Roles.User));

            IActionResult result = await controller.Toggle(Req());

            ServiceResult body = ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.True(body.Success);
            Assert.Equal((7, Roles.User, Req()), svc.LastToggle);
        }

        [Fact]
        public async Task Toggle_Failure_ReturnsBadRequest()
        {
            FakeReactionService svc = new() { ToggleResult = ServiceResult.Fail("nope") };
            ReactionController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(7, Roles.Banned));

            IActionResult result = await controller.Toggle(Req());

            ServiceResult body = ControllerTestHelpers.BadRequestValue<ServiceResult>(result);
            Assert.False(body.Success);
        }
    }
}
