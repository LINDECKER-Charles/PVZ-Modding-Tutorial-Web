using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Logs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    public class AdminLogsControllerTests
    {
        private sealed class FakeArchiveService : ILogArchiveService
        {
            public bool Called;
            public Task<int> WriteArchiveAsync(Stream output, DateTime? from, DateTime? to, CancellationToken ct = default)
            {
                Called = true;
                output.WriteByte(0x50); // 'P' — quelques octets pour simuler un zip
                return Task.FromResult(1);
            }
        }

        private static AdminLogsController Make(FakeArchiveService archive, RecordingAuditLogger audit)
        {
            AdminLogsController controller = new(archive, audit);
            DefaultHttpContext ctx = new();
            ctx.User = ControllerTestHelpers.MakePrincipal(2, Roles.Admin);
            controller.ControllerContext = new ControllerContext { HttpContext = ctx };
            return controller;
        }

        [Fact]
        public async Task Download_InvalidRange_ReturnsBadRequest_NoArchive()
        {
            FakeArchiveService archive = new();
            RecordingAuditLogger audit = new();
            AdminLogsController controller = Make(archive, audit);

            IActionResult result = await controller.Download(
                from: new DateTime(2026, 6, 2), to: new DateTime(2026, 6, 1), ct: default);

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.False(archive.Called);
        }

        [Fact]
        public async Task Download_Valid_ReturnsFileStream_AndAudits()
        {
            FakeArchiveService archive = new();
            RecordingAuditLogger audit = new();
            AdminLogsController controller = Make(archive, audit);

            IActionResult result = await controller.Download(from: null, to: null, ct: default);

            FileStreamResult file = Assert.IsType<FileStreamResult>(result);
            Assert.Equal("application/zip", file.ContentType);
            Assert.True(archive.Called);
            Assert.Contains(audit.Entries, e => e.action == "ADMIN_LOGS_DOWNLOADED");

            // Le stream renvoyé est ouvert sur un fichier temporaire DeleteOnClose : on le ferme.
            await file.FileStream.DisposeAsync();
        }
    }
}
