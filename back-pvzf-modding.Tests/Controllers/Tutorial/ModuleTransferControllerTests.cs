using BoilerplateJWT.API_Layer.Controllers.Tutorial;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Tutorial
{
    public class ModuleTransferControllerTests
    {
        private sealed class FakeTransferService : IModuleTransferService
        {
            public ServiceResult<ModuleExportFile> ExportResult =
                ServiceResult<ModuleExportFile>.Ok("ok", new ModuleExportFile(new byte[] { 1, 2 }, "module.zip"));
            public ServiceResult<ImportPreview> PreviewResult =
                ServiceResult<ImportPreview>.Ok("ok", new ImportPreview("1", true, new List<ModulePreview>(), 0));
            public ServiceResult<ImportReport> ImportResult =
                ServiceResult<ImportReport>.Ok("ok", new ImportReport("1", new List<ModuleImportResult>(), 0, new List<string>()));

            public Task<ServiceResult<ModuleExportFile>> ExportAsync(int actorId, string? actorRole, int moduleId, bool withTranslations) => Task.FromResult(ExportResult);
            public Task<ServiceResult<ImportPreview>> PreviewAsync(string? actorRole, Stream fileStream, string fileName) => Task.FromResult(PreviewResult);
            public Task<ServiceResult<ImportReport>> ImportAsync(int actorId, string? actorRole, Stream fileStream, string fileName, string mode) => Task.FromResult(ImportResult);

            public ServiceResult<string> TranslateResult = ServiceResult<string>.Ok("ok", "translated-slug");
            public Task<ServiceResult<string>> TranslateModuleAsync(int actorId, string? actorRole, int sourceModuleId, string? targetLanguage, CancellationToken ct = default) => Task.FromResult(TranslateResult);
        }

        private static ModuleTransferController Make(FakeTransferService svc)
        {
            ModuleTransferController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(1, Roles.Moddeur));
            return controller;
        }

        private static IFormFile MakeFile(long length = 3)
        {
            byte[] bytes = new byte[length];
            return new FormFile(new MemoryStream(bytes), 0, length, "file", "module.zip");
        }

        [Fact]
        public async Task Export_Success_ReturnsFile()
        {
            IActionResult result = await Make(new FakeTransferService()).Export(1);
            FileContentResult file = Assert.IsType<FileContentResult>(result);
            Assert.Equal("application/zip", file.ContentType);
            Assert.Equal("module.zip", file.FileDownloadName);
        }

        [Fact]
        public async Task Export_Failure_ReturnsBadRequest()
        {
            FakeTransferService svc = new() { ExportResult = ServiceResult<ModuleExportFile>.Fail("x") };
            Assert.IsType<BadRequestObjectResult>(await Make(svc).Export(1));
        }

        [Fact]
        public async Task Preview_NoFile_ReturnsBadRequest()
        {
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeTransferService()).Preview(null));
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeTransferService()).Preview(MakeFile(0)));
        }

        [Fact]
        public async Task Preview_Success_And_ServiceFailure()
        {
            ControllerTestHelpers.OkValue<ImportPreview>(await Make(new FakeTransferService()).Preview(MakeFile()));
            FakeTransferService fail = new() { PreviewResult = ServiceResult<ImportPreview>.Fail("x") };
            Assert.IsType<BadRequestObjectResult>(await Make(fail).Preview(MakeFile()));
        }

        [Fact]
        public async Task Import_NoFile_ReturnsBadRequest()
        {
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeTransferService()).Import(null));
        }

        [Fact]
        public async Task Import_Success_And_ServiceFailure()
        {
            ControllerTestHelpers.OkValue<ImportReport>(await Make(new FakeTransferService()).Import(MakeFile(), "create"));
            FakeTransferService fail = new() { ImportResult = ServiceResult<ImportReport>.Fail("x") };
            Assert.IsType<BadRequestObjectResult>(await Make(fail).Import(MakeFile()));
        }
    }
}
