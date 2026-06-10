using BoilerplateJWT.API_Layer.Controllers.Forum;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Forum
{
    public class TopicControllerTests
    {
        private sealed class FakeTopicService : ITopicService
        {
            public ServiceResult<string> CreateResult = ServiceResult<string>.Ok("ok", "slug");
            public ServiceResult MutationResult = ServiceResult.Ok("ok");
            public ServiceResult<BookmarkState> BookmarkResult = ServiceResult<BookmarkState>.Ok("ok", new BookmarkState(true));
            public TopicDetail? Detail;
            public int IncrementViewCount;
            public string? LastIncrementSlug;

            public Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateTopicRequest req) => Task.FromResult(CreateResult);
            public Task<ServiceResult> Update(int actorId, string? actorRole, int topicId, UpdateTopicRequest req) => Task.FromResult(MutationResult);
            public Task<ServiceResult> Delete(int actorId, string? actorRole, int topicId) => Task.FromResult(MutationResult);
            public Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole) => Task.FromResult(Detail);
            public Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId) => Task.FromResult(new PagedResult<TopicListItem>(new List<TopicListItem>(), 0, 20, 0));
            public Task<ServiceResult> Publish(int actorId, int topicId) => Task.FromResult(MutationResult);
            public Task<ServiceResult> Pin(int topicId, bool pinned) => Task.FromResult(MutationResult);
            public Task<ServiceResult> Lock(int topicId, bool locked) => Task.FromResult(MutationResult);
            public Task<ServiceResult> AcceptAnswer(int actorId, string? actorRole, int topicId, int commentId) => Task.FromResult(MutationResult);
            public Task IncrementView(string slug) { IncrementViewCount++; LastIncrementSlug = slug; return Task.CompletedTask; }
            public Task<ServiceResult<BookmarkState>> ToggleBookmark(int actorId, string? actorRole, int topicId) => Task.FromResult(BookmarkResult);
            public Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int topicId, string targetSlug) => Task.FromResult(MutationResult);
        }

        private sealed class FakeVoteService : IVoteService
        {
            public ServiceResult<VoteState> Result = ServiceResult<VoteState>.Ok("ok", new VoteState(1, 1));
            public Task<ServiceResult<VoteState>> Cast(int userId, string? userRole, int topicId, short value) => Task.FromResult(Result);
        }

        private static TopicController Make(FakeTopicService? topic = null, FakeVoteService? vote = null, StubReportService? report = null,
            int userId = 3, string role = Roles.User)
        {
            TopicController controller = new(topic ?? new FakeTopicService(), vote ?? new FakeVoteService(), report ?? new StubReportService());
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, role));
            return controller;
        }

        private static CreateTopicRequest CreateReq() => new("Title", TopicType.Question, "body", null, null, null, null, true);
        private static UpdateTopicRequest UpdateReq() => new("Title", "body", null, null, null, null);

        private static TopicDetail MakeDetail(TopicStatus status) => new(
            1, "slug", "Title", TopicType.Question, status, "body",
            new UserPreview(3, "user", "user", null, Roles.User, null),
            null, new List<string>(), new List<CodeSnippetDto>(), new List<ReactionSummary>(),
            0, false, false, null, DateTime.UtcNow, null, "en", null,
            new List<TopicTranslationLink>(), 0, null);

        [Fact]
        public async Task List_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<PagedResult<TopicListItem>>(await Make().List(new TopicQuery()));
        }

        [Fact]
        public async Task GetBySlug_NotFound_WhenServiceReturnsNull()
        {
            IActionResult result = await Make().GetBySlug("missing");
            Assert.IsType<NotFoundObjectResult>(result);
        }

        [Fact]
        public async Task GetBySlug_Published_IncrementsView()
        {
            FakeTopicService topic = new() { Detail = MakeDetail(TopicStatus.Published) };
            IActionResult result = await Make(topic).GetBySlug("slug");
            ControllerTestHelpers.OkValue<TopicDetail>(result);
            Assert.Equal(1, topic.IncrementViewCount);
            Assert.Equal("slug", topic.LastIncrementSlug);
        }

        [Fact]
        public async Task GetBySlug_Draft_DoesNotIncrementView()
        {
            FakeTopicService topic = new() { Detail = MakeDetail(TopicStatus.Draft) };
            IActionResult result = await Make(topic).GetBySlug("slug");
            ControllerTestHelpers.OkValue<TopicDetail>(result);
            Assert.Equal(0, topic.IncrementViewCount);
        }

        [Fact]
        public async Task Create_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult<string>>(await Make().Create(CreateReq()));
            FakeTopicService fail = new() { CreateResult = ServiceResult<string>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<string>>(await Make(fail).Create(CreateReq()));
        }

        [Fact]
        public async Task Update_Delete_Publish_Vote_Accept_Save_Report_LinkTranslation_AllSucceed()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().Update(1, UpdateReq()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().Delete(1));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().Publish(1));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(role: Roles.Admin).Pin(1, new PinRequest(true)));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(role: Roles.Admin).Lock(1, new LockRequest(true)));
            ControllerTestHelpers.OkValue<ServiceResult<VoteState>>(await Make().Vote(1, new CastVoteRequest(1)));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().AcceptAnswer(1, new AcceptAnswerRequest(5)));
            ControllerTestHelpers.OkValue<ServiceResult<BookmarkState>>(await Make().ToggleSave(1));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().Report(1, new ReportRequest("r")));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make().LinkTranslation(1, new LinkTopicTranslationRequest("other")));
        }

        [Fact]
        public async Task Mutations_Failure_ReturnBadRequest()
        {
            FakeTopicService fail = new() { MutationResult = ServiceResult.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).Update(1, UpdateReq()));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).Delete(1));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).Publish(1));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail, role: Roles.Admin).Pin(1, new PinRequest(false)));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail, role: Roles.Admin).Lock(1, new LockRequest(false)));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).AcceptAnswer(1, new AcceptAnswerRequest(5)));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).LinkTranslation(1, new LinkTopicTranslationRequest("other")));

            FakeVoteService voteFail = new() { Result = ServiceResult<VoteState>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<VoteState>>(await Make(vote: voteFail).Vote(1, new CastVoteRequest(1)));

            FakeTopicService bookmarkFail = new() { BookmarkResult = ServiceResult<BookmarkState>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<BookmarkState>>(await Make(bookmarkFail).ToggleSave(1));

            StubReportFail reportFail = new();
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(report: reportFail).Report(1, new ReportRequest("r")));
        }

        private sealed class StubReportFail : StubReportService
        {
            public override Task<ServiceResult> ReportTopic(int reporterId, string? reporterRole, int topicId, string? reason)
                => Task.FromResult(ServiceResult.Fail("x"));
        }
    }
}
