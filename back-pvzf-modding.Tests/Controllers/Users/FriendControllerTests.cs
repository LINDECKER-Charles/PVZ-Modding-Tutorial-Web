using BoilerplateJWT.API_Layer.Controllers.Users;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Friends;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Users
{
    public class FriendControllerTests
    {
        private sealed class FakeFriendRequestService : IFriendRequestService
        {
            public ServiceResult Result = ServiceResult.Ok("ok");
            public List<UserPreview> Friends = new();
            public List<FriendRequestDto> Requests = new();

            public Task<ServiceResult> SendRequest(int senderId, int targetId) => Task.FromResult(Result);
            public Task<ServiceResult> AcceptRequest(int currentUserId, int senderId) => Task.FromResult(Result);
            public Task<ServiceResult> RejectRequest(int currentUserId, int senderId) => Task.FromResult(Result);
            public Task<ServiceResult> CancelRequest(int currentUserId, int targetId) => Task.FromResult(Result);
            public Task<List<UserPreview>> GetFriends(int currentUserId) => Task.FromResult(Friends);
            public Task<List<FriendRequestDto>> GetReceivedRequests(int currentUserId) => Task.FromResult(Requests);
            public Task<List<FriendRequestDto>> GetSentRequests(int currentUserId) => Task.FromResult(Requests);
            public Task<ServiceResult> RemoveFriend(int currentUserId, int targetId) => Task.FromResult(Result);
        }

        private sealed class FakeUserRepository : IUserRepository
        {
            public User? Found = new() { Id = 42, Slug = "target", Username = "target", Email = "t@t", Password = "x", Role = Roles.User };

            public Task<User?> FindBySlugAsync(string slug, CancellationToken ct = default) => Task.FromResult(Found);
            public Task<User?> FindByEmailAsync(string email) => Task.FromResult<User?>(null);
            public Task<PagedResult<UsersInfo>> GetAllForAdminAsync(AdminUsersQuery query) => throw new NotSupportedException();
            public Task<UsersInfo?> GetByEmailForAdminAsync(string email) => throw new NotSupportedException();
        }

        private static FriendController Make(FakeFriendRequestService? svc = null, FakeUserRepository? repo = null, int userId = 3)
        {
            FriendController controller = new(svc ?? new FakeFriendRequestService(), repo ?? new FakeUserRepository());
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, Roles.User));
            return controller;
        }

        private static SlugDto Slug() => new() { Slug = "target" };

        [Fact]
        public async Task SendRequest_UserNotFound_Returns404()
        {
            FakeUserRepository repo = new() { Found = null };
            Assert.IsType<NotFoundObjectResult>(await Make(repo: repo).SendRequest(Slug()));
        }

        [Fact]
        public async Task SendRequest_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().SendRequest(Slug()));
            FakeFriendRequestService fail = new() { Result = ServiceResult.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).SendRequest(Slug()));
        }

        [Fact]
        public async Task Accept_Reject_Cancel_RemoveFriend_Success()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().AcceptRequest(Slug()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().RejectRequest(Slug()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().CancelRequest(Slug()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().RemoveFriend(Slug()));
        }

        [Fact]
        public async Task Accept_Reject_Cancel_RemoveFriend_UserNotFound()
        {
            FakeUserRepository repo = new() { Found = null };
            Assert.IsType<NotFoundObjectResult>(await Make(repo: repo).AcceptRequest(Slug()));
            Assert.IsType<NotFoundObjectResult>(await Make(repo: repo).RejectRequest(Slug()));
            Assert.IsType<NotFoundObjectResult>(await Make(repo: repo).CancelRequest(Slug()));
            Assert.IsType<NotFoundObjectResult>(await Make(repo: repo).RemoveFriend(Slug()));
        }

        [Fact]
        public async Task Mutations_ServiceFailure_ReturnBadRequest()
        {
            FakeFriendRequestService fail = new() { Result = ServiceResult.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).AcceptRequest(Slug()));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).RejectRequest(Slug()));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).CancelRequest(Slug()));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).RemoveFriend(Slug()));
        }

        [Fact]
        public async Task GetFriends_Received_Sent_ReturnOk()
        {
            ControllerTestHelpers.OkValue<List<UserPreview>>(await Make().GetFriends());
            ControllerTestHelpers.OkValue<List<FriendRequestDto>>(await Make().GetReceivedRequests());
            ControllerTestHelpers.OkValue<List<FriendRequestDto>>(await Make().GetSentRequests());
        }
    }
}
