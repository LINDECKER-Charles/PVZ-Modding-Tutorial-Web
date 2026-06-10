using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Tests.Controllers.Forum;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    public class AdminReportsControllerTests
    {
        private sealed class FakeReportService : StubReportService
        {
            public ServiceResult ResolveResult = ServiceResult.Ok("ok");
            public (int page, int pageSize, ReportStatus? status, ReportTargetType? type)? LastList;
            public (int moderatorId, int reportId, bool approved, string? note)? LastResolve;

            public override Task<PagedResult<ReportItem>> GetReports(int page, int pageSize, ReportStatus? status, ReportTargetType? type)
            {
                LastList = (page, pageSize, status, type);
                return Task.FromResult(new PagedResult<ReportItem>(new List<ReportItem>(), 0, pageSize, 0));
            }

            public override Task<ServiceResult> ResolveReport(int moderatorId, int reportId, bool approved, string? note)
            {
                LastResolve = (moderatorId, reportId, approved, note);
                return Task.FromResult(ResolveResult);
            }
        }

        private static AdminReportsController Make(FakeReportService svc, int userId = 2)
        {
            AdminReportsController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, Roles.Moderateur));
            return controller;
        }

        [Fact]
        public async Task List_ReturnsOk_ForwardsFilters()
        {
            FakeReportService svc = new();
            IActionResult result = await Make(svc).List(2, 50, ReportStatus.Open, ReportTargetType.Topic);
            ControllerTestHelpers.OkValue<PagedResult<ReportItem>>(result);
            Assert.Equal((2, 50, (ReportStatus?)ReportStatus.Open, (ReportTargetType?)ReportTargetType.Topic), svc.LastList);
        }

        [Fact]
        public async Task Resolve_Success_PassesApprovedTrue()
        {
            FakeReportService svc = new();
            IActionResult result = await Make(svc, 8).Resolve(5, new ResolveReportRequest("note"));
            ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.Equal((8, 5, true, "note"), svc.LastResolve);
        }

        [Fact]
        public async Task Reject_Success_PassesApprovedFalse_NullBodyTolerated()
        {
            FakeReportService svc = new();
            IActionResult result = await Make(svc).Reject(5, null);
            ControllerTestHelpers.OkValue<ServiceResult>(result);
            Assert.Equal((2, 5, false, (string?)null), svc.LastResolve);
        }

        [Fact]
        public async Task Resolve_Failure_ReturnsBadRequest()
        {
            FakeReportService svc = new() { ResolveResult = ServiceResult.Fail("x") };
            ControllerTestHelpers.BadRequestValue<ServiceResult>(await Make(svc).Resolve(5, new ResolveReportRequest(null)));
        }
    }
}
