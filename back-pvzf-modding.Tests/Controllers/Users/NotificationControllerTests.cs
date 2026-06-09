using BoilerplateJWT.API_Layer.Controllers.Users;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Users
{
    public class NotificationControllerTests
    {
        private sealed class FakeNotificationService : INotificationService
        {
            public int UnreadCount = 4;
            public bool MarkReadResult = true;
            public bool MarkAllCalled;
            public bool ClearAllCalled;
            public PagedResult<NotificationDto> ListResult = new(new List<NotificationDto>(), 0, 20, 0);

            public Task<PagedResult<NotificationDto>> ListForUser(int userId, int limit, int offset) => Task.FromResult(ListResult);
            public Task<int> CountUnread(int userId) => Task.FromResult(UnreadCount);
            public Task<bool> MarkRead(int userId, int notificationId) => Task.FromResult(MarkReadResult);
            public Task MarkAllRead(int userId) { MarkAllCalled = true; return Task.CompletedTask; }
            public Task ClearAllAsync(int userId) { ClearAllCalled = true; return Task.CompletedTask; }

            public Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null) => Task.CompletedTask;
            public Task CreateAsync(int userId, string type, string message, string? link = null) => Task.CompletedTask;
            public Task MarkAsReadAsync(int userId, int notificationId) => Task.CompletedTask;
            public Task MarkAllAsReadAsync(int userId) => Task.CompletedTask;
            public Task<List<Notification>> GetUserNotifications(int userId) => Task.FromResult(new List<Notification>());
        }

        private static NotificationController Make(FakeNotificationService svc, int userId = 3)
        {
            NotificationController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, Roles.User));
            return controller;
        }

        [Fact]
        public async Task List_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<PagedResult<NotificationDto>>(await Make(new FakeNotificationService()).List());
        }

        [Fact]
        public async Task UnreadCount_ReturnsOk_WithCount()
        {
            IActionResult result = await Make(new FakeNotificationService { UnreadCount = 7 }).UnreadCount();
            object body = ControllerTestHelpers.OkBody(result);
            Assert.Equal(7, body.GetType().GetProperty("count")!.GetValue(body));
        }

        [Fact]
        public async Task MarkRead_Found_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeNotificationService { MarkReadResult = true }).MarkRead(5));
        }

        [Fact]
        public async Task MarkRead_NotFound_Returns404()
        {
            IActionResult result = await Make(new FakeNotificationService { MarkReadResult = false }).MarkRead(5);
            Assert.IsType<NotFoundObjectResult>(result);
        }

        [Fact]
        public async Task MarkAllRead_ReturnsOk_AndInvokesService()
        {
            FakeNotificationService svc = new();
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(svc).MarkAllRead());
            Assert.True(svc.MarkAllCalled);
        }

        [Fact]
        public async Task ClearAll_ReturnsOk_AndInvokesService()
        {
            FakeNotificationService svc = new();
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(svc).ClearAll());
            Assert.True(svc.ClearAllCalled);
        }
    }
}
