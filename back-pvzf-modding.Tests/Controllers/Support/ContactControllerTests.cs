using System.Reflection;
using BoilerplateJWT.API_Layer.Controllers.Support;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Support;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Infrastructure.Services.Application.Support;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Support
{
    /// <summary>
    /// POST public /api/contact : transmission de l'identité optionnelle (anonyme vs connecté),
    /// mapping succès/échec, et garde-fous déclaratifs (AllowAnonymous + RateLimit strict).
    /// </summary>
    public class ContactControllerTests
    {
        private sealed class StubContactService : IContactService
        {
            public ServiceResult SubmitResult = ServiceResult.Ok("ok");
            public (CreateContactRequest request, int? userId)? LastSubmit;

            public Task<ServiceResult> SubmitAsync(CreateContactRequest request, int? userId)
            {
                LastSubmit = (request, userId);
                return Task.FromResult(SubmitResult);
            }

            public Task<PagedResult<ContactRequestItem>> GetRequestsAsync(
                int page, int pageSize, ContactRequestType? type, ContactRequestStatus? status) =>
                throw new NotSupportedException();

            public Task<ServiceResult> SetStatusAsync(int adminId, int requestId, ContactRequestStatus status) =>
                throw new NotSupportedException();
        }

        private static CreateContactRequest SomeRequest() =>
            new(ContactRequestType.Problem, "a@x.com", "Sujet", "Message valide ici.", null);

        [Fact]
        public async Task Submit_Anonymous_PassesNullUserId()
        {
            StubContactService svc = new();
            ContactController controller = new ContactController(svc)
                .WithUser(ControllerTestHelpers.Anonymous());

            IActionResult result = await controller.Submit(SomeRequest());

            ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.Null(svc.LastSubmit!.Value.userId);
        }

        [Fact]
        public async Task Submit_Authenticated_PassesUserId()
        {
            StubContactService svc = new();
            ContactController controller = new ContactController(svc)
                .WithUser(ControllerTestHelpers.MakePrincipal(42, "USER"));

            await controller.Submit(SomeRequest());

            Assert.Equal(42, svc.LastSubmit!.Value.userId);
        }

        [Fact]
        public async Task Submit_ServiceFailure_ReturnsBadRequest()
        {
            StubContactService svc = new() { SubmitResult = ServiceResult.Fail("invalide") };
            ContactController controller = new ContactController(svc)
                .WithUser(ControllerTestHelpers.Anonymous());

            ControllerTestHelpers.BadRequestValue<ServiceResult>(await controller.Submit(SomeRequest()));
        }

        [Fact]
        public void Controller_IsPublic_AndStrictlyRateLimited()
        {
            Type t = typeof(ContactController);
            Assert.NotNull(t.GetCustomAttribute<AllowAnonymousAttribute>());

            MethodInfo submit = t.GetMethod(nameof(ContactController.Submit))!;
            RateLimitAttribute? rateLimit = submit.GetCustomAttribute<RateLimitAttribute>();
            Assert.NotNull(rateLimit);
        }
    }
}
