using BoilerplateJWT.API_Layer.Controllers.Tutorial;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Tutorial
{
    public class ModuleControllerTests
    {
        private sealed class FakeModuleService : IModuleService
        {
            public ServiceResult<string> CreateResult = ServiceResult<string>.Ok("ok", "slug");
            public ServiceResult MutationResult = ServiceResult.Ok("ok");
            public ModuleDetail? Detail;
            public IReadOnlyList<ModuleListItem> ListResult = new List<ModuleListItem>();
            public ContentViewer? LastViewer;

            public Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateModuleRequest req) => Task.FromResult(CreateResult);
            public Task<ServiceResult> Update(int actorId, string? actorRole, int moduleId, UpdateModuleRequest req) => Task.FromResult(MutationResult);
            public Task<ServiceResult> Delete(int actorId, string? actorRole, int moduleId) => Task.FromResult(MutationResult);
            public Task<ServiceResult> Reorder(int actorId, string? actorRole, ReorderRequest req) => Task.FromResult(MutationResult);
            public Task<ModuleDetail?> GetBySlug(string slug, ContentViewer viewer, bool includeDrafts)
            {
                LastViewer = viewer;
                return Task.FromResult(Detail);
            }
            public Task<IReadOnlyList<ModuleListItem>> ListCurriculum(TutorialQuery query, ContentViewer viewer) => Task.FromResult(ListResult);
            public Task<IReadOnlyList<ModuleListItem>> ListByAuthor(string authorSlug) => Task.FromResult(ListResult);
        }

        private sealed class FakeModuleTransferService : IModuleTransferService
        {
            public ServiceResult<string> DuplicateResult = ServiceResult<string>.Ok("ok", "slug-copie");

            public Task<ServiceResult<ModuleExportFile>> ExportAsync(int actorId, string? actorRole, int moduleId)
                => throw new NotSupportedException();
            public Task<ServiceResult<ImportPreview>> PreviewAsync(string? actorRole, Stream fileStream, string fileName)
                => throw new NotSupportedException();
            public Task<ServiceResult<ImportReport>> ImportAsync(int actorId, string? actorRole, Stream fileStream, string fileName, string mode)
                => throw new NotSupportedException();
            public Task<ServiceResult<string>> DuplicateModuleAsync(int actorId, string? actorRole, int sourceModuleId, CancellationToken ct = default)
                => Task.FromResult(DuplicateResult);
        }

        private static ModuleController Make(
            FakeModuleService svc, int userId = 1, string role = Roles.Moddeur,
            FakeModuleTransferService? transfer = null)
        {
            ModuleController controller = new(svc, transfer ?? new FakeModuleTransferService());
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, role));
            return controller;
        }

        private static CreateModuleRequest CreateReq() => new("Title", "summary", "en", true);
        private static UpdateModuleRequest UpdateReq() => new("Title", "summary", ContentStatus.Published);

        [Fact]
        public async Task List_And_ListByAuthor_ReturnOk()
        {
            ControllerTestHelpers.OkValue<List<ModuleListItem>>(await Make(new FakeModuleService()).List(new TutorialQuery()));
            ControllerTestHelpers.OkValue<List<ModuleListItem>>(await Make(new FakeModuleService()).ListByAuthor("author"));
        }

        [Fact]
        public async Task GetBySlug_NotFound_And_Found()
        {
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeModuleService()).GetBySlug("x"));
            FakeModuleService found = new() { Detail = ModuleDetailFactory.Empty() };
            ControllerTestHelpers.OkValue<ModuleDetail>(await Make(found).GetBySlug("x"));
        }

        [Fact]
        public async Task GetBySlug_PassesCallerIdentityToVisibilityRule()
        {
            FakeModuleService svc = new() { Detail = ModuleDetailFactory.Empty() };
            await Make(svc, userId: 42, role: Roles.Admin).GetBySlug("x");
            Assert.Equal(ContentViewer.Of(42, Roles.Admin), svc.LastViewer);
        }

        [Fact]
        public async Task Update_InvisibleDraft_Returns404()
        {
            FakeModuleService svc = new() { MutationResult = ServiceResult.NotFound("Module introuvable.") };
            Assert.IsType<NotFoundObjectResult>(await Make(svc).Update(1, UpdateReq()));
        }

        [Fact]
        public async Task Create_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult<string>>(await Make(new FakeModuleService()).Create(CreateReq()));
            FakeModuleService fail = new() { CreateResult = ServiceResult<string>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<string>>(await Make(fail).Create(CreateReq()));
        }

        [Fact]
        public async Task Duplicate_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult<string>>(
                await Make(new FakeModuleService()).Duplicate(1));

            FakeModuleTransferService failTransfer = new() { DuplicateResult = ServiceResult<string>.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult<string>>(
                await Make(new FakeModuleService(), transfer: failTransfer).Duplicate(1));
        }

        [Fact]
        public async Task Mutations_Success_And_Failure()
        {
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeModuleService()).Update(1, UpdateReq()));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeModuleService()).Reorder(new ReorderRequest(new List<int> { 1 })));
            ControllerTestHelpers.OkValue<ServiceResult>(await Make(new FakeModuleService(), role: Roles.Admin).Delete(1));

            FakeModuleService fail = new() { MutationResult = ServiceResult.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).Update(1, UpdateReq()));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail).Reorder(new ReorderRequest(new List<int>())));
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(fail, role: Roles.Admin).Delete(1));
        }
    }
}
