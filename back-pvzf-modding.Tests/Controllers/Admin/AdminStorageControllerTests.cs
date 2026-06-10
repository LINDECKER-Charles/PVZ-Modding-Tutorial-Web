using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage;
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
            public bool RecalculateCalled;

            public Task<StorageStats> GetAsync(CancellationToken ct = default) => Task.FromResult(Stats);
            public Task<StorageStats> RecalculateAsync(CancellationToken ct = default)
            {
                RecalculateCalled = true;
                return Task.FromResult(Stats);
            }
            public Task<PagedResult<StorageImageItem>?> ListImagesAsync(string? folder, int page, int pageSize, CancellationToken ct = default)
                => Task.FromResult(ImagesResult);
        }

        private static AdminStorageController Make(FakeStorageStatsService svc, RecordingAuditLogger? audit = null)
        {
            AdminStorageController controller = new(svc, audit ?? new RecordingAuditLogger());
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
    }
}
