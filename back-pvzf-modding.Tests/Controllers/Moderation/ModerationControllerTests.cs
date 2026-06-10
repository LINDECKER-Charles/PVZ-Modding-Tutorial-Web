using BoilerplateJWT.API_Layer.Controllers.Moderation;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Moderation;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Moderation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Moderation
{
    public class ModerationControllerTests
    {
        private const string NotFound = "Ressource introuvable.";
        private const string Forbidden = "Action non autorisée.";

        private sealed class FakeModerationService : IModerationService
        {
            public ServiceResult Result = ServiceResult.Ok("ok");
            public Task<ServiceResult> HideTopic(int actorId, string? actorRole, int topicId, string? reason) => Task.FromResult(Result);
            public Task<ServiceResult> UnhideTopic(int actorId, string? actorRole, int topicId) => Task.FromResult(Result);
            public Task<ServiceResult> HideComment(int actorId, string? actorRole, int commentId, string? reason) => Task.FromResult(Result);
            public Task<ServiceResult> UnhideComment(int actorId, string? actorRole, int commentId) => Task.FromResult(Result);
            public Task<ServiceResult> FreezeUser(int actorId, string? actorRole, int targetUserId, string? reason) => Task.FromResult(Result);
            public Task<ServiceResult> UnfreezeUser(int actorId, string? actorRole, int targetUserId) => Task.FromResult(Result);
        }

        private static ModerationController Make(ServiceResult result)
        {
            ModerationController controller = new(new FakeModerationService { Result = result });
            controller.WithUser(ControllerTestHelpers.MakePrincipal(2, Roles.Moderateur));
            return controller;
        }

        private static ModerationReasonRequest Reason() => new("abuse");

        [Fact]
        public async Task Actions_Success_ReturnOk()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(ServiceResult.Ok("ok")).FreezeUser(9, Reason()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(ServiceResult.Ok("ok")).UnfreezeUser(9));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(ServiceResult.Ok("ok")).HideTopic(1, Reason()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(ServiceResult.Ok("ok")).UnhideTopic(1));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(ServiceResult.Ok("ok")).HideComment(1, Reason()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(ServiceResult.Ok("ok")).UnhideComment(1));
        }

        [Fact]
        public async Task Map_NotFound_Returns404()
        {
            IActionResult result = await Make(ServiceResult.Fail(NotFound)).HideTopic(1, Reason());
            NotFoundObjectResult nf = Assert.IsType<NotFoundObjectResult>(result);
            Assert.IsType<ServiceResult>(nf.Value);
        }

        [Fact]
        public async Task Map_Forbidden_Returns403()
        {
            IActionResult result = await Make(ServiceResult.Fail(Forbidden)).FreezeUser(9, Reason());
            ObjectResult obj = Assert.IsType<ObjectResult>(result);
            Assert.Equal(StatusCodes.Status403Forbidden, obj.StatusCode);
        }

        [Fact]
        public async Task Map_GenericFailure_Returns400()
        {
            IActionResult result = await Make(ServiceResult.Fail("autre")).UnhideComment(1);
            ControllerTestHelpers.BadRequestValue<ServiceResult>(result);
        }
    }
}
