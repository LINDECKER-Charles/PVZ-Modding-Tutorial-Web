using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    public class AdminStorageControllerTests
    {
        private sealed class FakeStorageStatsService : IStorageStatsService
        {
            public StorageStats Stats = new(0, 0,
                new List<StorageFolderStat>(), new List<StorageExtensionStat>(), new List<StorageFileStat>(),
                DateTime.UtcNow, true);
            public PagedResult<StorageImageItem>? ImagesResult = new(new List<StorageImageItem>(), 0, 24, 0);
            public StorageBrowseResult? BrowseResult =
                new(new List<StorageBrowseEntry>(), 0, string.Empty,
                    new List<StorageBreadcrumb> { new("wwwroot", string.Empty) });
            public StorageFileResolved? FileResult;
            public UserStorageStat? UserStorageResult = new(7, 0, 0, new List<StorageFolderStat>());
            public bool RecalculateCalled;
            public long InlinePreviewMaxBytes => 512 * 1024;

            public Task<StorageStats> GetAsync(CancellationToken ct = default) => Task.FromResult(Stats);
            public Task<StorageStats> RecalculateAsync(CancellationToken ct = default)
            {
                RecalculateCalled = true;
                return Task.FromResult(Stats);
            }
            public Task<PagedResult<StorageImageItem>?> ListImagesAsync(string? folder, int page, int pageSize, CancellationToken ct = default)
                => Task.FromResult(ImagesResult);

            public Task<StorageBrowseResult?> BrowseAsync(string? path, string? sortBy, bool desc, int page, int pageSize, CancellationToken ct = default)
                => Task.FromResult(BrowseResult);

            public bool TryResolveFile(string? relativePath, out StorageFileResolved resolved)
            {
                resolved = FileResult!;
                return FileResult != null;
            }

            public Task<UserStorageStat?> GetUserStorageAsync(int userId, CancellationToken ct = default)
                => Task.FromResult(UserStorageResult);
        }

        private sealed class FakeUploadMigrationService : IUploadMigrationService
        {
            public bool Called;
            public UploadMigrationReport Report =
                new(0, 0, 0, 0, 0, 0, new List<string>());

            public Task<UploadMigrationReport> MigrateAsync(CancellationToken ct = default)
            {
                Called = true;
                return Task.FromResult(Report);
            }
        }

        private static AdminStorageController Make(
            FakeStorageStatsService svc, RecordingAuditLogger? audit = null, FakeUploadMigrationService? migration = null)
        {
            AdminStorageController controller = new(
                svc, migration ?? new FakeUploadMigrationService(), audit ?? new RecordingAuditLogger());
            controller.WithUser(ControllerTestHelpers.MakePrincipal(2, Roles.Admin));
            return controller;
        }

        [Fact]
        public async Task Get_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<StorageStats>(await Make(new FakeStorageStatsService()).Get(default));
        }

        [Fact]
        public async Task Recalculate_ReturnsOk_AndAudits()
        {
            FakeStorageStatsService svc = new();
            RecordingAuditLogger audit = new();
            ControllerTestHelpers.OkValue<StorageStats>(await Make(svc, audit).Recalculate(default));
            Assert.True(svc.RecalculateCalled);
            Assert.Contains(audit.Entries, e => e.action == "ADMIN_STORAGE_RECALCULATED");
        }

        [Fact]
        public async Task Images_Valid_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<PagedResult<StorageImageItem>>(
                await Make(new FakeStorageStatsService()).Images("uploads", 1, 24, default));
        }

        [Fact]
        public async Task Images_InvalidFolder_ReturnsBadRequest()
        {
            FakeStorageStatsService svc = new() { ImagesResult = null };
            IActionResult result = await Make(svc).Images("../escape", 1, 24, default);
            Assert.IsType<BadRequestObjectResult>(result);
        }

        // ----------------------------- browse -----------------------------

        [Fact]
        public async Task Browse_Valid_ReturnsOk_AndAudits()
        {
            FakeStorageStatsService svc = new();
            RecordingAuditLogger audit = new();
            IActionResult result = await Make(svc, audit).Browse("uploads", "name", false, 1, 50, default);

            ControllerTestHelpers.OkValue<StorageBrowseResult>(result);
            Assert.Contains(audit.Entries, e => e.action == "ADMIN_STORAGE_BROWSE");
        }

        [Fact]
        public async Task Browse_InvalidPath_ReturnsProblem400_AndDoesNotAudit()
        {
            FakeStorageStatsService svc = new() { BrowseResult = null };
            RecordingAuditLogger audit = new();
            IActionResult result = await Make(svc, audit).Browse("../escape", null, false, 1, 50, default);

            BadRequestObjectResult obj = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
            Assert.IsAssignableFrom<ProblemDetails>(obj.Value);
            Assert.DoesNotContain(audit.Entries, e => e.action == "ADMIN_STORAGE_BROWSE");
        }

        // ----------------------------- file -----------------------------

        [Fact]
        public async Task File_Existing_StreamsAttachment_AndAudits()
        {
            string tmp = Path.Combine(Path.GetTempPath(), $"sf-{Guid.NewGuid():N}.bin");
            File.WriteAllBytes(tmp, new byte[16]);
            try
            {
                FakeStorageStatsService svc = new()
                {
                    FileResult = new StorageFileResolved(tmp, "data.bin", "application/octet-stream", 16)
                };
                RecordingAuditLogger audit = new();
                IActionResult result = await Make(svc, audit).File("uploads/data.bin", false, default);

                FileStreamResult fsr = Assert.IsType<FileStreamResult>(result);
                Assert.Equal("application/octet-stream", fsr.ContentType);
                Assert.Equal("data.bin", fsr.FileDownloadName); // attachment
                fsr.FileStream.Dispose();
                Assert.Contains(audit.Entries, e => e.action == "ADMIN_STORAGE_FILE_ACCESS");
            }
            finally { File.Delete(tmp); }
        }

        [Fact]
        public async Task File_InlineImage_ServesInline_NoDownloadName()
        {
            string tmp = Path.Combine(Path.GetTempPath(), $"sf-{Guid.NewGuid():N}.png");
            File.WriteAllBytes(tmp, new byte[16]);
            try
            {
                FakeStorageStatsService svc = new()
                {
                    FileResult = new StorageFileResolved(tmp, "pic.png", "image/png", 16)
                };
                AdminStorageController controller = Make(svc);
                IActionResult result = await controller.File("uploads/pic.png", true, default);

                FileStreamResult fsr = Assert.IsType<FileStreamResult>(result);
                Assert.True(string.IsNullOrEmpty(fsr.FileDownloadName)); // inline => pas de nom de téléchargement
                Assert.Contains("inline", controller.Response.Headers.ContentDisposition.ToString());
                fsr.FileStream.Dispose();
            }
            finally { try { File.Delete(tmp); } catch (IOException) { /* AV peut verrouiller transitoirement le .png */ } }
        }

        [Fact]
        public async Task File_Missing_ReturnsProblem400()
        {
            FakeStorageStatsService svc = new() { FileResult = null };
            IActionResult result = await Make(svc).File("../escape", false, default);

            BadRequestObjectResult obj = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
            Assert.IsAssignableFrom<ProblemDetails>(obj.Value);
        }

        // ----------------------------- per-user storage (feature 40) -----------------------------

        [Fact]
        public async Task UserStorage_Found_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<UserStorageStat>(
                await Make(new FakeStorageStatsService()).UserStorage(7, default));
        }

        [Fact]
        public async Task UserStorage_NoUploads_ReturnsNotFound()
        {
            FakeStorageStatsService svc = new() { UserStorageResult = null };
            IActionResult result = await Make(svc).UserStorage(99, default);

            NotFoundObjectResult obj = Assert.IsType<NotFoundObjectResult>(result);
            Assert.IsAssignableFrom<ProblemDetails>(obj.Value);
        }

        // ----------------------------- migration (feature 40) -----------------------------

        [Fact]
        public async Task MigrateUploads_ReturnsOk_RunsMigration_AndAudits()
        {
            FakeStorageStatsService svc = new();
            FakeUploadMigrationService migration = new();
            RecordingAuditLogger audit = new();

            ControllerTestHelpers.OkValue<UploadMigrationReport>(
                await Make(svc, audit, migration).MigrateUploads(default));

            Assert.True(migration.Called);
            Assert.Contains(audit.Entries, e => e.action == "ADMIN_UPLOADS_MIGRATED");
        }
    }
}
