using BoilerplateJWT.API_Layer.Controllers.Users;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Messaging;
using BoilerplateJWT.Tests.Controllers.Forum;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Users
{
    public class MessagingControllerTests
    {
        private static ConversationDto Conversation() =>
            new(1, new ConversationUserDto(4, "other", "other", Roles.User, false, null, false), null, null, 0, DateTime.UtcNow);

        private static MessageDto Message() =>
            new(1, 1, 3, "Text", "hi", null, null, DateTime.UtcNow, null);

        private sealed class FakeMessagingService : IMessagingService
        {
            public ServiceResult<ConversationDto> ConvResult = ServiceResult<ConversationDto>.Ok("ok", Conversation());
            public ServiceResult<MessageDto> SendResult = ServiceResult<MessageDto>.Ok("ok", Message());
            public ServiceResult<PagedResult<MessageDto>> ListMessagesResult =
                ServiceResult<PagedResult<MessageDto>>.Ok("ok", new PagedResult<MessageDto>(new List<MessageDto>(), 0, 30, 0));
            public PagedResult<ConversationDto> Conversations = new(new List<ConversationDto>(), 0, 20, 0);
            public int? MarkReadResult = 2;
            public int UnreadCount = 5;
            public MessageMediaFile? Media;

            public Task<ServiceResult<ConversationDto>> GetOrCreateConversation(int actorId, int otherUserId) => Task.FromResult(ConvResult);
            public Task<ServiceResult<MessageDto>> SendMessage(int actorId, string? actorRole, int conversationId, string body) => Task.FromResult(SendResult);
            public Task<ServiceResult<MessageDto>> SendImageMessage(int actorId, string? actorRole, int conversationId, IFormFile file) => Task.FromResult(SendResult);
            public Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int ownerId, int conversationId, string fileName) => Task.FromResult(Media);
            public Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int conversationId, string fileName) => Task.FromResult(Media);
            public Task<PagedResult<ConversationDto>> ListConversations(int actorId, int limit, int offset) => Task.FromResult(Conversations);
            public Task<ServiceResult<PagedResult<MessageDto>>> ListMessages(int actorId, int conversationId, int limit, int offset) => Task.FromResult(ListMessagesResult);
            public Task<int?> MarkConversationRead(int actorId, int conversationId) => Task.FromResult(MarkReadResult);
            public Task<int> CountUnread(int actorId) => Task.FromResult(UnreadCount);
        }

        private sealed class FakeReportService : StubReportService
        {
            public ServiceResult ReportMessageResult = ServiceResult.Ok("ok");
            public override Task<ServiceResult> ReportMessage(int reporterId, string? reporterRole, int messageId, string? reason)
                => Task.FromResult(ReportMessageResult);
        }

        private static MessagingController Make(FakeMessagingService? svc = null, FakeReportService? report = null, int userId = 3)
        {
            MessagingController controller = new(svc ?? new FakeMessagingService(), report ?? new FakeReportService());
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, Roles.User));
            return controller;
        }

        private static IFormFile MakeFile()
        {
            byte[] bytes = { 1, 2, 3 };
            return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "i.png");
        }

        [Fact]
        public async Task StartConversation_Success_ReturnsData_And_Failure()
        {
            ControllerTestHelpers.OkValue<ConversationDto>(await Make().StartConversation(new StartConversationRequest(4)));
            FakeMessagingService fail = new() { ConvResult = ServiceResult<ConversationDto>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<ConversationDto>>(await Make(fail).StartConversation(new StartConversationRequest(4)));
        }

        [Fact]
        public async Task ListConversations_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<PagedResult<ConversationDto>>(await Make().ListConversations());
        }

        [Fact]
        public async Task ListMessages_Success_ReturnsData_And_NotFound()
        {
            ControllerTestHelpers.OkValue<PagedResult<MessageDto>>(await Make().ListMessages(1));
            FakeMessagingService fail = new() { ListMessagesResult = ServiceResult<PagedResult<MessageDto>>.Fail("x") };
            Assert.IsType<NotFoundObjectResult>(await Make(fail).ListMessages(1));
        }

        [Fact]
        public async Task Send_Success_BadRequest_And_RateLimited()
        {
            ControllerTestHelpers.OkValue<MessageDto>(await Make().Send(new SendMessageRequest(1, "hi")));

            FakeMessagingService bad = new() { SendResult = ServiceResult<MessageDto>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<MessageDto>>(await Make(bad).Send(new SendMessageRequest(1, "hi")));

            FakeMessagingService limited = new() { SendResult = ServiceResult<MessageDto>.Fail("slow", ServiceErrorKind.RateLimited) };
            ObjectResult obj = Assert.IsType<ObjectResult>(await Make(limited).Send(new SendMessageRequest(1, "hi")));
            Assert.Equal(StatusCodes.Status429TooManyRequests, obj.StatusCode);
        }

        [Fact]
        public async Task SendImage_Success_BadRequest_And_RateLimited()
        {
            ControllerTestHelpers.OkValue<MessageDto>(await Make().SendImage(1, MakeFile()));

            FakeMessagingService bad = new() { SendResult = ServiceResult<MessageDto>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<MessageDto>>(await Make(bad).SendImage(1, MakeFile()));

            FakeMessagingService limited = new() { SendResult = ServiceResult<MessageDto>.Fail("slow", ServiceErrorKind.RateLimited) };
            ObjectResult obj = Assert.IsType<ObjectResult>(await Make(limited).SendImage(1, MakeFile()));
            Assert.Equal(StatusCodes.Status429TooManyRequests, obj.StatusCode);
        }

        [Fact]
        public async Task GetMedia_NotFound_WhenServiceNull()
        {
            // Schéma par utilisateur (feature 40) : ownerId + conversationId + fileName.
            Assert.IsType<NotFoundResult>(await Make().GetMedia(5, 1, "x.webp"));
        }

        [Fact]
        public async Task GetMediaLegacy_NotFound_WhenServiceNull()
        {
            Assert.IsType<NotFoundResult>(await Make().GetMediaLegacy(1, "x.webp"));
        }

        [Fact]
        public async Task GetMedia_Found_ReturnsPhysicalFile()
        {
            string tmp = Path.Combine(Path.GetTempPath(), $"mm-{Guid.NewGuid():N}.webp");
            File.WriteAllBytes(tmp, new byte[8]);
            try
            {
                FakeMessagingService svc = new() { Media = new MessageMediaFile(tmp, "image/webp") };
                IActionResult result = await Make(svc).GetMedia(5, 1, "x.webp");
                PhysicalFileResult file = Assert.IsType<PhysicalFileResult>(result);
                Assert.Equal("image/webp", file.ContentType);
            }
            finally { try { File.Delete(tmp); } catch (IOException) { } }
        }

        [Fact]
        public async Task MarkRead_Success_And_NotFound()
        {
            IActionResult ok = await Make().MarkRead(1);
            object body = ControllerTestHelpers.OkBody(ok);
            Assert.Equal(2, body.GetType().GetProperty("marked")!.GetValue(body));

            FakeMessagingService missing = new() { MarkReadResult = null };
            Assert.IsType<NotFoundObjectResult>(await Make(missing).MarkRead(1));
        }

        [Fact]
        public async Task UnreadCount_ReturnsOk_WithCount()
        {
            IActionResult result = await Make(new FakeMessagingService { UnreadCount = 9 }).UnreadCount();
            object body = ControllerTestHelpers.OkBody(result);
            Assert.Equal(9, body.GetType().GetProperty("count")!.GetValue(body));
        }

        [Fact]
        public async Task Report_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().Report(1, new ReportRequest("spam")));
            FakeReportService fail = new() { ReportMessageResult = ServiceResult.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(report: fail).Report(1, new ReportRequest("spam")));
        }
    }
}
