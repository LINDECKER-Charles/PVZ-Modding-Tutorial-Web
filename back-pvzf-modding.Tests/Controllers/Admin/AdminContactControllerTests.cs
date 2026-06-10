using System.Reflection;
using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Support;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Support;
using BoilerplateJWT.Infrastructure.Services.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    /// <summary>
    /// Back-office /api/admin/contact : autorisation déclarative restreinte à ADMIN+
    /// (AdminPolicy), transmission des filtres de liste, validation du corps de statut
    /// et mapping succès/échec.
    /// </summary>
    public class AdminContactControllerTests
    {
        private sealed class StubContactService : IContactService
        {
            public ServiceResult StatusResult = ServiceResult.Ok("ok");
            public (int page, int pageSize, ContactRequestType? type, ContactRequestStatus? status)? LastList;
            public (int adminId, int requestId, ContactRequestStatus status)? LastSetStatus;

            public Task<ServiceResult> SubmitAsync(CreateContactRequest request, int? userId) =>
                throw new NotSupportedException();

            public Task<PagedResult<ContactRequestItem>> GetRequestsAsync(
                int page, int pageSize, ContactRequestType? type, ContactRequestStatus? status)
            {
                LastList = (page, pageSize, type, status);
                return Task.FromResult(new PagedResult<ContactRequestItem>(new List<ContactRequestItem>(), 0, pageSize, 0));
            }

            public Task<ServiceResult> SetStatusAsync(int adminId, int requestId, ContactRequestStatus status)
            {
                LastSetStatus = (adminId, requestId, status);
                return Task.FromResult(StatusResult);
            }
        }

        private static AdminContactController Make(StubContactService svc, int userId = 2)
        {
            AdminContactController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, Roles.Admin));
            return controller;
        }

        [Fact]
        public async Task List_ReturnsOk_ForwardsFilters()
        {
            StubContactService svc = new();
            IActionResult result = await Make(svc).List(3, 50, ContactRequestType.Feedback, ContactRequestStatus.New);

            ControllerTestHelpers.OkValue<PagedResult<ContactRequestItem>>(result);
            Assert.Equal(
                (3, 50, (ContactRequestType?)ContactRequestType.Feedback, (ContactRequestStatus?)ContactRequestStatus.New),
                svc.LastList);
        }

        [Fact]
        public async Task SetStatus_Success_PassesAdminIdAndStatus()
        {
            StubContactService svc = new();
            IActionResult result = await Make(svc, 8)
                .SetStatus(5, new UpdateContactStatusRequest(ContactRequestStatus.Processed));

            ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.Equal((8, 5, ContactRequestStatus.Processed), svc.LastSetStatus);
        }

        [Theory]
        [InlineData(true)]  // corps null
        [InlineData(false)] // statut null
        public async Task SetStatus_MissingStatus_ReturnsBadRequest_WithoutServiceCall(bool nullBody)
        {
            StubContactService svc = new();
            UpdateContactStatusRequest? body = nullBody ? null : new UpdateContactStatusRequest(null);

            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(svc).SetStatus(5, body));
            Assert.Null(svc.LastSetStatus);
        }

        [Fact]
        public async Task SetStatus_ServiceFailure_ReturnsBadRequest()
        {
            StubContactService svc = new() { StatusResult = ServiceResult.Fail("introuvable") };
            ControllerTestHelpers.BadRequestValue<ServiceResult>(
                await Make(svc).SetStatus(999, new UpdateContactStatusRequest(ContactRequestStatus.Processed)));
        }

        [Fact]
        public void Controller_RequiresAdminPolicy()
        {
            AuthorizeAttribute? authorize =
                typeof(AdminContactController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.NotNull(authorize);
            Assert.Equal(Roles.AdminPolicy, authorize.Roles);
        }
    }
}
