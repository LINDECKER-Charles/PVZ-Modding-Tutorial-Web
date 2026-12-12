using BoilerplateJWT.API_Layer.Controllers.Users;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Users
{
    public class SecurityControllerTests
    {
        private sealed class FakeSecurityService : ISecurityService
        {
            public PasswordResetResult ResetResult = PasswordResetResult.Ok("done");
            public bool EmailTaken = false;
            public bool RequestCalled;
            public string? RequestedEmail;

            public Task RequestPasswordResetAsync(string? email, CancellationToken ct = default)
            {
                RequestCalled = true;
                RequestedEmail = email;
                return Task.CompletedTask;
            }

            public Task<PasswordResetResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
                => Task.FromResult(ResetResult);

            public Task<bool> IsEmailTakenAsync(string? email, CancellationToken ct = default) => Task.FromResult(EmailTaken);
        }

        private static SecurityController Make(FakeSecurityService svc)
        {
            SecurityController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));
            return controller;
        }

        [Fact]
        public async Task ResendPassword_AlwaysOk_AndInvokesService()
        {
            FakeSecurityService svc = new();
            IActionResult result = await Make(svc).ResendPassword(new EmailAddressRequest("a@b.com"));
            Assert.IsType<OkObjectResult>(result);
            Assert.True(svc.RequestCalled);
            Assert.Equal("a@b.com", svc.RequestedEmail);
        }

        [Fact]
        public async Task ResetPassword_Success_And_Failure()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeSecurityService()).ResetPassword(new ResetPasswordRequest("tok", "newpassword123")));
            FakeSecurityService fail = new() { ResetResult = PasswordResetResult.Fail("bad token") };
            Assert.IsType<BadRequestObjectResult>(await Make(fail).ResetPassword(new ResetPasswordRequest("tok", "newpassword123")));
        }

        [Fact]
        public async Task CheckEmailAvailability_ReturnsBool()
        {
            IActionResult taken = await Make(new FakeSecurityService { EmailTaken = true }).CheckEmailAvailability(new EmailAddressRequest("a@b.com"));
            Assert.True((bool)((OkObjectResult)taken).Value!);

            IActionResult free = await Make(new FakeSecurityService { EmailTaken = false }).CheckEmailAvailability(new EmailAddressRequest("a@b.com"));
            Assert.False((bool)((OkObjectResult)free).Value!);
        }
    }
}
