using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    public class AdminAuditLogControllerTests
    {
        private sealed class FakeReader : IAuditLogReader
        {
            public AuditLogQuery? LastQuery;
            public AuditLogPage Page = new();
            public Task<AuditLogPage> QueryAsync(AuditLogQuery query, CancellationToken ct = default)
            {
                LastQuery = query;
                return Task.FromResult(Page);
            }

            public Task<TrafficAggregate> AggregateTrafficAsync(int days, int topEndpoints, CancellationToken ct = default)
                => Task.FromResult(new TrafficAggregate());
        }

        private static AdminAuditLogController Make(FakeReader reader, StubAdminUserService users, string role)
        {
            AdminAuditLogController controller = new(reader, users);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(1, role));
            return controller;
        }

        [Fact]
        public async Task Query_SuperAdmin_NoExclusions_ForwardsFilters()
        {
            FakeReader reader = new();
            StubAdminUserService users = new() { SuperAdminIds = new List<int> { 99 } };

            IActionResult result = await Make(reader, users, Roles.SuperAdmin)
                .Query(userId: 5, action: "LOGIN", method: new[] { "POST", " " }, path: "/x", ip: "1.1.1.1", status: 200, from: null, to: null, limit: 10, offset: 2);

            Assert.IsType<OkObjectResult>(result);
            Assert.Equal(5, reader.LastQuery!.UserId);
            Assert.Null(reader.LastQuery.ExcludeUserIds);
            Assert.Equal(new List<string> { "POST" }, reader.LastQuery.Methods);
            Assert.Equal(10, reader.LastQuery.Limit);
        }

        [Fact]
        public async Task Query_NonSuperAdmin_ExcludesSuperAdminIds()
        {
            FakeReader reader = new();
            StubAdminUserService users = new() { SuperAdminIds = new List<int> { 99, 100 } };

            IActionResult result = await Make(reader, users, Roles.Admin)
                .Query(userId: null, action: null, method: null, path: null, ip: null, status: null, from: null, to: null);

            Assert.IsType<OkObjectResult>(result);
            Assert.NotNull(reader.LastQuery!.ExcludeUserIds);
            Assert.Contains(99, reader.LastQuery.ExcludeUserIds!);
            Assert.Contains(100, reader.LastQuery.ExcludeUserIds!);
        }

        [Fact]
        public async Task Query_NonSuperAdmin_TargetingSuperAdmin_ReturnsForbid()
        {
            FakeReader reader = new();
            StubAdminUserService users = new() { SuperAdminIds = new List<int> { 99 } };

            IActionResult result = await Make(reader, users, Roles.Admin)
                .Query(userId: 99, action: null, method: null, path: null, ip: null, status: null, from: null, to: null);

            Assert.IsType<ForbidResult>(result);
            Assert.Null(reader.LastQuery);
        }
    }
}
