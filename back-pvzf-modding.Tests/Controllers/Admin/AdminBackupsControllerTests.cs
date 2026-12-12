using System.Reflection;
using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using BoilerplateJWT.Tests.Admin.Backups;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    /// <summary>
    /// /api/admin/backups : réservé SUPER_ADMIN (ni ADMIN ni policy élargie), déclenchement
    /// borné en débit, audité au départ, 409 sans audit quand rien ne part.
    /// </summary>
    public sealed class AdminBackupsControllerTests
    {
        private sealed class StubBackupService : IBackupService
        {
            public BackupStartOutcome Outcome = new(
                BackupStartStatus.Started,
                new BackupRunState(true, BackupTrigger.Manual, DateTimeOffset.UnixEpoch, null));
            public int? LastUser;

            public BackupRunState GetState() => Outcome.State;

            public BackupStartOutcome TryStartManual(int? userId)
            {
                LastUser = userId;
                return Outcome;
            }

            public Task<BackupRunResult?> RunNightlyAsync(CancellationToken ct) => throw new NotSupportedException();
        }

        private sealed class StubStatusService : IBackupStatusService
        {
            public Task<BackupStatusResponse> GetAsync(CancellationToken ct) => Task.FromResult(new BackupStatusResponse(
                false, false, false, null, null, 3, 30, 26,
                new BackupFreshness(null, null, null, null, true),
                new BackupFreshness(null, null, null, null, true),
                new BackupRunStateResponse(false, null, null, null),
                [], [], null, null));
        }

        private readonly StubBackupService _backups = new();
        private readonly BackupAuditRecorder _audit = new();

        private AdminBackupsController Make(int userId = 5)
        {
            AdminBackupsController controller = new(new StubStatusService(), _backups, _audit);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(userId, Roles.SuperAdmin));
            return controller;
        }

        [Fact]
        public void Controller_IsRestrictedToSuperAdminOnly()
        {
            AuthorizeAttribute authorize = Assert.Single(typeof(AdminBackupsController).GetCustomAttributes<AuthorizeAttribute>());

            Assert.Equal(Roles.SuperAdmin, authorize.Roles);
            Assert.Null(authorize.Policy);
            foreach (MethodInfo action in typeof(AdminBackupsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                Assert.Empty(action.GetCustomAttributes<AllowAnonymousAttribute>());
                Assert.All(action.GetCustomAttributes<AuthorizeAttribute>(), a => Assert.Equal(Roles.SuperAdmin, a.Roles));
            }
        }

        [Theory]
        [InlineData(nameof(AdminBackupsController.Get))]
        [InlineData(nameof(AdminBackupsController.Run))]
        public void Actions_AreRateLimited(string action)
        {
            Assert.NotNull(typeof(AdminBackupsController).GetMethod(action)!.GetCustomAttribute<RateLimitAttribute>());
        }

        [Fact]
        public async Task Get_ReturnsStatus()
        {
            IActionResult result = await Make().Get(CancellationToken.None);

            Assert.False(ControllerTestHelpers.OkValue<BackupStatusResponse>(result).Configured);
        }

        [Fact]
        public async Task Run_Started_Returns202_AndAuditsTrigger()
        {
            IActionResult result = await Make(userId: 9).Run();

            AcceptedResult accepted = Assert.IsType<AcceptedResult>(result);
            BackupRunStateResponse state = Assert.IsType<BackupRunStateResponse>(accepted.Value);
            Assert.True(state.Running);
            Assert.Equal(9, _backups.LastUser);
            var entry = Assert.Single(_audit.Entries);
            Assert.Equal("ADMIN_BACKUP_TRIGGERED", entry.Action);
            Assert.Equal(9, entry.UserId);
        }

        [Theory]
        [InlineData(BackupStartStatus.Busy)]
        [InlineData(BackupStartStatus.NotConfigured)]
        public async Task Run_Refused_Returns409_WithoutAudit(BackupStartStatus status)
        {
            _backups.Outcome = _backups.Outcome with { Status = status };

            IActionResult result = await Make().Run();

            ConflictObjectResult conflict = Assert.IsType<ConflictObjectResult>(result);
            Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ProblemDetails>(conflict.Value).Status);
            Assert.Empty(_audit.Entries);
        }
    }
}
