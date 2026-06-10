using BoilerplateJWT.API_Layer.Controllers.Tutorial;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Tutorial
{
    public class LessonControllerTests
    {
        private sealed class FakeLessonService : ILessonService
        {
            public ServiceResult<string> StringResult = ServiceResult<string>.Ok("ok", "slug");
            public ServiceResult MutationResult = ServiceResult.Ok("ok");
            public LessonDetail? Detail;
            public IReadOnlyList<TranslationLink>? Translations = new List<TranslationLink>();
            public ServiceResult<IReadOnlyList<LessonVersionListItem>> VersionsResult =
                ServiceResult<IReadOnlyList<LessonVersionListItem>>.Ok("ok", new List<LessonVersionListItem>());
            public ServiceResult<LessonVersionDetail> VersionResult =
                ServiceResult<LessonVersionDetail>.Fail("none");
            public ServiceResult<CreatedLessonTranslation> TranslateResult =
                ServiceResult<CreatedLessonTranslation>.Ok("ok", new CreatedLessonTranslation(2, "slug-en", "en"));

            public Task<ServiceResult<string>> Create(int actorId, string? actorRole, int moduleId, CreateLessonRequest req) => Task.FromResult(StringResult);
            public Task<ServiceResult> Update(int actorId, string? actorRole, int lessonId, UpdateLessonRequest req) => Task.FromResult(MutationResult);
            public Task<ServiceResult> Delete(int actorId, string? actorRole, int lessonId) => Task.FromResult(MutationResult);
            public Task<ServiceResult> Reorder(int actorId, string? actorRole, int moduleId, ReorderRequest req) => Task.FromResult(MutationResult);
            public Task<ServiceResult<string>> CreateDiscussion(int actorId, string? actorRole, int lessonId) => Task.FromResult(StringResult);
            public Task<LessonDetail?> GetBySlug(string slug, string? actorRole, bool includeDrafts) => Task.FromResult(Detail);
            public Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int lessonId, LinkTranslationRequest req) => Task.FromResult(MutationResult);
            public Task<IReadOnlyList<TranslationLink>?> ListTranslations(string slug, int? actorId, string? actorRole) => Task.FromResult(Translations);
            public Task<ServiceResult<CreatedLessonTranslation>> Translate(int actorId, string? actorRole, int lessonId, string? targetLanguage) => Task.FromResult(TranslateResult);
            public Task<ServiceResult<IReadOnlyList<LessonVersionListItem>>> GetVersions(string? actorRole, int lessonId) => Task.FromResult(VersionsResult);
            public Task<ServiceResult<LessonVersionDetail>> GetVersion(string? actorRole, int lessonId, int versionNumber) => Task.FromResult(VersionResult);
            public Task<ServiceResult> RestoreVersion(int actorId, string? actorRole, int lessonId, int versionNumber) => Task.FromResult(MutationResult);
        }

        private sealed class FakeMediaUploadService : ITutorialMediaUploadService
        {
            public Task<TutorialMediaUploadResult> UploadAsync(IFormFile file)
                => Task.FromResult(new TutorialMediaUploadResult("/m/x.webp", "srcset", 100, 50));
        }

        private static LessonController Make(FakeLessonService svc, int userId = 1, string role = Roles.Moddeur)
        {
            LessonController controller = new(svc, new FakeMediaUploadService());
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, role));
            return controller;
        }

        private static CreateLessonRequest CreateReq() => new("Title", "summary", true);
        private static UpdateLessonRequest UpdateReq() => new("Title", "summary", null, null);

        [Fact]
        public async Task GetBySlug_NotFound_And_Found()
        {
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeLessonService()).GetBySlug("x"));
            FakeLessonService found = new() { Detail = MakeDetail() };
            ControllerTestHelpers.OkValue<LessonDetail>(await Make(found).GetBySlug("x"));
        }

        [Fact]
        public async Task Create_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult<string>>(await Make(new FakeLessonService()).Create(1, CreateReq()));
            FakeLessonService fail = new() { StringResult = ServiceResult<string>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<string>>(await Make(fail).Create(1, CreateReq()));
        }

        [Fact]
        public async Task Update_Reorder_Delete_LinkTranslation_RestoreVersion_Success()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeLessonService()).Update(1, UpdateReq()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeLessonService()).Reorder(1, new ReorderRequest(new List<int> { 1, 2 })));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeLessonService(), role: Roles.Admin).Delete(1));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeLessonService()).LinkTranslation(1, new LinkTranslationRequest("other")));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeLessonService()).RestoreVersion(1, 2));
        }

        [Fact]
        public async Task Mutations_Failure_ReturnBadRequest()
        {
            FakeLessonService fail = new() { MutationResult = ServiceResult.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).Update(1, UpdateReq()));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).Reorder(1, new ReorderRequest(new List<int>())));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail, role: Roles.Admin).Delete(1));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).LinkTranslation(1, new LinkTranslationRequest("o")));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).RestoreVersion(1, 2));
        }

        [Fact]
        public async Task CreateDiscussion_Success_ReturnsSlugBody_And_Failure()
        {
            IActionResult ok = await Make(new FakeLessonService()).CreateDiscussion(1);
            object body = ControllerTestHelpers.OkBody(ok);
            Assert.Equal("slug", body.GetType().GetProperty("slug")!.GetValue(body));

            FakeLessonService fail = new() { StringResult = ServiceResult<string>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<string>>(await Make(fail).CreateDiscussion(1));
        }

        [Fact]
        public async Task UploadMedia_ReturnsOk()
        {
            byte[] bytes = { 1, 2, 3 };
            IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "i.png");
            ControllerTestHelpers.OkValue<MediaUploadResponse>(await Make(new FakeLessonService()).UploadMedia(file));
        }

        [Fact]
        public async Task ListTranslations_NotFound_And_Found()
        {
            FakeLessonService missing = new() { Translations = null };
            Assert.IsType<NotFoundObjectResult>(await Make(missing).ListTranslations("x"));
            ControllerTestHelpers.OkValue<List<TranslationLink>>(await Make(new FakeLessonService()).ListTranslations("x"));
        }

        [Fact]
        public async Task GetVersions_Success_ReturnsData_And_Failure()
        {
            ControllerTestHelpers.OkValue<List<LessonVersionListItem>>(await Make(new FakeLessonService()).GetVersions(1));
            FakeLessonService fail = new() { VersionsResult = ServiceResult<IReadOnlyList<LessonVersionListItem>>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<IReadOnlyList<LessonVersionListItem>>>(await Make(fail).GetVersions(1));
        }

        [Fact]
        public async Task GetVersion_Failure_ReturnsBadRequest()
        {
            ControllerTestHelpers.BadRequestValue<ServiceResult<LessonVersionDetail>>(await Make(new FakeLessonService()).GetVersion(1, 2));
        }

        private static LessonDetail MakeDetail() => LessonDetailFactory.Empty();
    }
}
