using System.Security.Claims;
using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Repositories.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using BoilerplateJWT.Tests.TestDoubles;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    public class AdminControllerTests
    {
        private sealed class FakeUserRepository : IUserRepository
        {
            public PagedResult<UsersInfo> All = new(new List<UsersInfo>(), 0, 20, 0);
            public UsersInfo? ByEmail;

            public Task<PagedResult<UsersInfo>> GetAllForAdminAsync(AdminUsersQuery query) => Task.FromResult(All);
            public Task<UsersInfo?> GetByEmailForAdminAsync(string email) => Task.FromResult(ByEmail);
            public Task<User?> FindByEmailAsync(string email) => Task.FromResult<User?>(null);
            public Task<User?> FindBySlugAsync(string slug, CancellationToken ct = default) => Task.FromResult<User?>(null);
        }

        private sealed class FakeAdminContentService : IAdminContentService
        {
            public bool SoftDeleteResult = true;
            public PagedResult<AdminUserContentItem> Content = new(new List<AdminUserContentItem>(), 0, 20, 0);
            public AdminModerationDashboard Dashboard = new(
                new ModerationBucket(new List<LessonListItem>(), new List<TopicListItem>()),
                new ModerationBucket(new List<LessonListItem>(), new List<TopicListItem>()));

            public Task<PagedResult<AdminUserContentItem>> GetUserContent(int userId, int page, int pageSize) => Task.FromResult(Content);
            public Task<bool> SoftDelete(AdminContentType type, int id) => Task.FromResult(SoftDeleteResult);
            public Task<AdminModerationDashboard> GetModerationDashboard(int actorId) => Task.FromResult(Dashboard);
        }

        private sealed class FakeAdminModerationService : IAdminModerationService
        {
            public PagedResult<AdminConversationMessageItem>? ConversationMessages = new(new List<AdminConversationMessageItem>(), 0, 20, 0);
            public AdminUserMediaFile? MediaFile;
            public (int UserId, string? Path)? LastResolveCall;

            public Task<PagedResult<AdminUserMessageItem>> GetUserMessages(int userId, int page, int pageSize) => Task.FromResult(new PagedResult<AdminUserMessageItem>(new List<AdminUserMessageItem>(), 0, pageSize, 0));
            public Task<PagedResult<AdminUserMediaItem>> GetUserMedia(ContentViewer viewer, int userId, int page, int pageSize) => Task.FromResult(new PagedResult<AdminUserMediaItem>(new List<AdminUserMediaItem>(), 0, pageSize, 0));
            public Task<PagedResult<AdminUserConversationItem>> GetUserConversations(int userId, int page, int pageSize) => Task.FromResult(new PagedResult<AdminUserConversationItem>(new List<AdminUserConversationItem>(), 0, pageSize, 0));
            public Task<PagedResult<AdminConversationMessageItem>?> GetConversationMessages(int userId, int conversationId, int page, int pageSize) => Task.FromResult(ConversationMessages);
            public Task<AdminUserMediaFile?> ResolveUserMediaFileAsync(int userId, string? relativePath)
            {
                LastResolveCall = (userId, relativePath);
                return Task.FromResult(MediaFile);
            }
        }

        private sealed class FakeWebHostEnvironment : IWebHostEnvironment
        {
            public string EnvironmentName { get; set; } = "Development";
            public string ApplicationName { get; set; } = "test";
            public string WebRootPath { get; set; } = Path.GetTempPath();
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; } = "";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        private static User TargetUser(int id = 50, string role = Roles.User, string? pdp = null) => new()
        {
            Id = id, Email = "target@test.local", Username = "target", Slug = "target",
            Password = "x", Role = role, PdpPath = pdp
        };

        private static AdminController Make(
            FakeUserRepository? repo = null,
            StubAdminUserService? users = null,
            FakeAdminContentService? content = null,
            FakeAdminModerationService? moderation = null,
            RecordingAuditLogger? audit = null,
            int actorId = 2,
            string actorRole = Roles.Admin,
            RecordingSessionRevoker? revoker = null)
        {
            AdminController controller = new(
                repo ?? new FakeUserRepository(),
                users ?? new StubAdminUserService(),
                new FakeWebHostEnvironment(),
                audit ?? new RecordingAuditLogger(),
                content ?? new FakeAdminContentService(),
                moderation ?? new FakeAdminModerationService(),
                revoker ?? new RecordingSessionRevoker());

            ClaimsPrincipal principal = new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, actorId.ToString()),
                new Claim(ClaimTypes.Role, actorRole)
            }, "test"));
            controller.WithUser(principal);
            return controller;
        }

        // ----------------------------- GetAll / GetUser -----------------------------

        [Fact]
        public async Task GetAll_InvalidRole_ReturnsBadRequest()
        {
            Assert.IsType<BadRequestObjectResult>(await Make().GetAll(role: "NOPE"));
        }

        [Fact]
        public async Task GetAll_Valid_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<PagedResult<UsersInfo>>(await Make().GetAll(role: Roles.User));
            ControllerTestHelpers.OkValue<PagedResult<UsersInfo>>(await Make().GetAll());
        }

        [Fact]
        public async Task GetUser_Found_And_NotFound()
        {
            FakeUserRepository repo = new() { ByEmail = new UsersInfo(1, "a@b.com", "u", Roles.User, true, DateTime.UtcNow) };
            ControllerTestHelpers.OkValue<UsersInfo>(await Make(repo).GetUser("a@b.com"));
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserRepository()).GetUser("a@b.com"));
        }

        // ----------------------------- PatchUser -----------------------------

        [Fact]
        public async Task PatchUser_WeakPassword_ReturnsBadRequest()
        {
            IActionResult result = await Make().PatchUser(new UpdateUserAdminRequest(null, "short", null), "a@b.com");
            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task PatchUser_UserNotFound_Returns404()
        {
            StubAdminUserService users = new() { TrackedUser = null };
            Assert.IsType<NotFoundObjectResult>(await Make(users: users).PatchUser(new UpdateUserAdminRequest("name", null, null), "a@b.com"));
        }

        [Fact]
        public async Task PatchUser_CannotActOnHigherRank_ReturnsForbid()
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser(role: Roles.SuperAdmin) };
            Assert.IsType<ForbidResult>(await Make(users: users).PatchUser(new UpdateUserAdminRequest("name", null, null), "a@b.com"));
        }

        [Fact]
        public async Task PatchUser_Success_SavesChanges()
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser() };
            IActionResult result = await Make(users: users).PatchUser(new UpdateUserAdminRequest("name", null, null), "a@b.com");
            Assert.IsType<OkObjectResult>(result);
            Assert.True(users.SaveChangesCalled);
        }

        [Fact]
        public async Task PatchUser_UsernameOnly_AuditsWithoutRevocation()
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser() };
            RecordingAuditLogger audit = new();
            RecordingSessionRevoker revoker = new();

            Assert.IsType<OkObjectResult>(await Make(users: users, audit: audit, revoker: revoker)
                .PatchUser(new UpdateUserAdminRequest("name", null, null), "a@b.com"));

            Assert.Contains(audit.Entries, e => e.action == "ADMIN_USER_UPDATED" && e.userId == 2);
            Assert.Empty(revoker.Revoked);
        }

        [Theory]
        [InlineData("Str0ng!Passw0rd", null)]
        [InlineData(null, "other@test.local")]
        public async Task PatchUser_CredentialChangeOnOtherUser_AuditsAndRevokesSessions(string? password, string? email)
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser(id: 50) };
            RecordingAuditLogger audit = new();
            RecordingSessionRevoker revoker = new();

            Assert.IsType<OkObjectResult>(await Make(users: users, audit: audit, revoker: revoker)
                .PatchUser(new UpdateUserAdminRequest(null, password, email), "a@b.com"));

            Assert.Contains(audit.Entries, e => e.action == "ADMIN_USER_UPDATED");
            Assert.Contains(revoker.Revoked, r => r.UserId == 50 && r.ActorId == 2);
        }

        [Theory]
        [InlineData("Str0ng!Passw0rd", null)]
        [InlineData(null, "other@test.local")]
        public async Task PatchUser_OwnCredentials_AreRefused_WithoutCurrentPasswordPath(string? password, string? email)
        {
            // L'administrateur passe par son profil (mot de passe actuel exigé) : une session
            // d'administrateur volée ne permet pas de détourner le compte par cet endpoint.
            StubAdminUserService users = new() { TrackedUser = TargetUser(id: 2) }; // actorId == 2
            RecordingSessionRevoker revoker = new();

            Assert.IsType<BadRequestObjectResult>(await Make(users: users, revoker: revoker)
                .PatchUser(new UpdateUserAdminRequest(null, password, email), "a@b.com"));

            Assert.False(users.SaveChangesCalled);
            Assert.Empty(revoker.Revoked);
        }

        // ----------------------------- PatchUserRole -----------------------------

        [Theory]
        [InlineData(Roles.Moddeur, Roles.User)]
        [InlineData(Roles.Moderateur, Roles.Banned)]
        public async Task PatchUserRole_DemotionOrBan_RevokesSessions(string from, string to)
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser(id: 50, role: from) };
            RecordingSessionRevoker revoker = new();

            Assert.IsType<OkObjectResult>(await Make(users: users, revoker: revoker)
                .PatchUserRole(new UpdateUserRoleRequest(to), "a@b.com"));

            Assert.Contains(revoker.Revoked, r => r.UserId == 50);
        }

        [Fact]
        public async Task PatchUserRole_Promotion_RefreshesStateWithoutRevoking()
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser(id: 50, role: Roles.User) };
            RecordingSessionRevoker revoker = new();

            Assert.IsType<OkObjectResult>(await Make(users: users, revoker: revoker)
                .PatchUserRole(new UpdateUserRoleRequest(Roles.Moddeur), "a@b.com"));

            Assert.Empty(revoker.Revoked);
            Assert.Contains(50, revoker.Refreshed);
        }

        [Fact]
        public async Task PatchUserRole_InvalidRole_ReturnsBadRequest()
        {
            Assert.IsType<BadRequestObjectResult>(await Make().PatchUserRole(new UpdateUserRoleRequest("NOPE"), "a@b.com"));
        }

        [Fact]
        public async Task PatchUserRole_SuperAdmin_Refused()
        {
            Assert.IsType<BadRequestObjectResult>(await Make().PatchUserRole(new UpdateUserRoleRequest(Roles.SuperAdmin), "a@b.com"));
        }

        [Fact]
        public async Task PatchUserRole_UserNotFound_Returns404()
        {
            StubAdminUserService users = new() { TrackedUser = null };
            Assert.IsType<NotFoundObjectResult>(await Make(users: users).PatchUserRole(new UpdateUserRoleRequest(Roles.Moddeur), "a@b.com"));
        }

        [Fact]
        public async Task PatchUserRole_TargetIsSuperAdmin_Forbid()
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser(role: Roles.SuperAdmin) };
            Assert.IsType<ForbidResult>(await Make(users: users).PatchUserRole(new UpdateUserRoleRequest(Roles.Moddeur), "a@b.com"));
        }

        [Fact]
        public async Task PatchUserRole_Self_ReturnsBadRequest()
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser(id: 2) }; // actorId == 2
            Assert.IsType<BadRequestObjectResult>(await Make(users: users).PatchUserRole(new UpdateUserRoleRequest(Roles.Moddeur), "a@b.com"));
        }

        [Fact]
        public async Task PatchUserRole_AssigningRankAboveSelf_Forbid()
        {
            // Admin (rank 4) tries to assign ADMIN (rank 4) -> >= own rank -> Forbid
            StubAdminUserService users = new() { TrackedUser = TargetUser(role: Roles.User) };
            Assert.IsType<ForbidResult>(await Make(users: users).PatchUserRole(new UpdateUserRoleRequest(Roles.Admin), "a@b.com"));
        }

        [Fact]
        public async Task PatchUserRole_Success_SavesAndAudits()
        {
            StubAdminUserService users = new() { TrackedUser = TargetUser(role: Roles.User) };
            RecordingAuditLogger audit = new();
            IActionResult result = await Make(users: users, audit: audit).PatchUserRole(new UpdateUserRoleRequest(Roles.Moddeur), "a@b.com");
            Assert.IsType<OkObjectResult>(result);
            Assert.True(users.SaveChangesCalled);
            Assert.Contains(audit.Entries, e => e.action == "ADMIN_ROLE_CHANGED");
        }

        // ----------------------------- GetUserPdp -----------------------------

        [Fact]
        public async Task GetUserPdp_NotFound_WhenMissingUserOrPdpOrFile()
        {
            Assert.IsType<NotFoundObjectResult>(await Make(users: new StubAdminUserService { TrackedUser = null }).GetUserPdp("a@b.com"));
            Assert.IsType<NotFoundResult>(await Make(users: new StubAdminUserService { TrackedUser = TargetUser(pdp: null) }).GetUserPdp("a@b.com"));
            Assert.IsType<NotFoundResult>(await Make(users: new StubAdminUserService { TrackedUser = TargetUser(pdp: "uploads/missing.webp") }).GetUserPdp("a@b.com"));
        }

        // ----------------------------- DeleteUser -----------------------------

        [Fact]
        public async Task DeleteUser_NotFound_Forbid_Success()
        {
            Assert.IsType<NotFoundObjectResult>(await Make(users: new StubAdminUserService { TrackedUser = null }).DeleteUser("a@b.com"));

            StubAdminUserService higher = new() { TrackedUser = TargetUser(role: Roles.SuperAdmin) };
            Assert.IsType<ForbidResult>(await Make(users: higher).DeleteUser("a@b.com"));

            StubAdminUserService ok = new() { TrackedUser = TargetUser(role: Roles.User) };
            RecordingAuditLogger audit = new();
            Assert.IsType<OkObjectResult>(await Make(users: ok, audit: audit).DeleteUser("a@b.com"));
            Assert.NotNull(ok.DeletedUser);
            Assert.Contains(audit.Entries, e => e.action == "ADMIN_USER_DELETED");
        }

        // ----------------------------- Content + moderation -----------------------------

        [Fact]
        public async Task GetUserContent_NotFound_And_Ok()
        {
            Assert.IsType<NotFoundObjectResult>(await Make(users: new StubAdminUserService { Exists = false }).GetUserContent(50));
            ControllerTestHelpers.OkValue<PagedResult<AdminUserContentItem>>(await Make(users: new StubAdminUserService { Exists = true }).GetUserContent(50));
        }

        [Fact]
        public async Task GetUserMessages_Guard_NotFound_Forbid_Ok()
        {
            // GuardInspect: target role null -> 404
            Assert.IsType<NotFoundObjectResult>(await Make(users: new StubAdminUserService { Role = null }).GetUserMessages(50));

            // Admin inspecting a SUPER_ADMIN target -> Forbid
            Assert.IsType<ForbidResult>(await Make(users: new StubAdminUserService { Role = Roles.SuperAdmin }).GetUserMessages(50));

            // Allowed
            RecordingAuditLogger audit = new();
            ControllerTestHelpers.OkValue<PagedResult<AdminUserMessageItem>>(
                await Make(users: new StubAdminUserService { Role = Roles.User }, audit: audit).GetUserMessages(50));
            Assert.Contains(audit.Entries, e => e.action == "ADMIN_USER_MESSAGES_VIEWED");
        }

        [Fact]
        public async Task GetUserMedia_And_Conversations_Ok()
        {
            ControllerTestHelpers.OkValue<PagedResult<AdminUserMediaItem>>(
                await Make(users: new StubAdminUserService { Role = Roles.User }).GetUserMedia(50));
            ControllerTestHelpers.OkValue<PagedResult<AdminUserConversationItem>>(
                await Make(users: new StubAdminUserService { Role = Roles.User }).GetUserConversations(50));
        }

        [Fact]
        public async Task GetUserMediaFile_Guard_NotFound_Forbid()
        {
            // GuardInspect : cible inexistante -> 404 ; cible non surclassée -> Forbid.
            Assert.IsType<NotFoundObjectResult>(
                await Make(users: new StubAdminUserService { Role = null }).GetUserMediaFile(50, "uploads/forum-media/a.png"));
            Assert.IsType<ForbidResult>(
                await Make(users: new StubAdminUserService { Role = Roles.SuperAdmin }).GetUserMediaFile(50, "uploads/forum-media/a.png"));
        }

        [Fact]
        public async Task GetUserMediaFile_Unresolved_NotFound_Resolved_StreamsInline()
        {
            // Chemin refusé par le service (catégorie interdite, traversal, absent...) -> 404.
            FakeAdminModerationService moderation = new() { MediaFile = null };
            Assert.IsType<NotFoundObjectResult>(
                await Make(users: new StubAdminUserService { Role = Roles.User }, moderation: moderation).GetUserMediaFile(50, "logs/app.log"));
            Assert.Equal((50, "logs/app.log"), moderation.LastResolveCall);

            // Résolu -> flux physique avec le content-type du fichier.
            moderation.MediaFile = new AdminUserMediaFile(Path.Combine(Path.GetTempPath(), "a.png"), "image/png");
            PhysicalFileResult file = Assert.IsType<PhysicalFileResult>(
                await Make(users: new StubAdminUserService { Role = Roles.User }, moderation: moderation).GetUserMediaFile(50, "uploads/forum-media/a.png"));
            Assert.Equal("image/png", file.ContentType);
        }

        [Fact]
        public async Task GetConversationMessages_Ok_And_NotFound()
        {
            ControllerTestHelpers.OkValue<PagedResult<AdminConversationMessageItem>>(
                await Make(users: new StubAdminUserService { Role = Roles.User }).GetConversationMessages(50, 1));

            FakeAdminModerationService missing = new() { ConversationMessages = null };
            Assert.IsType<NotFoundObjectResult>(
                await Make(users: new StubAdminUserService { Role = Roles.User }, moderation: missing).GetConversationMessages(50, 1));
        }

        [Fact]
        public async Task GetUserMessages_SelfInspection_Allowed()
        {
            // actorId 2 inspecting userId 2, even with equal/higher target rank
            ControllerTestHelpers.OkValue<PagedResult<AdminUserMessageItem>>(
                await Make(users: new StubAdminUserService { Role = Roles.Admin }, actorId: 2).GetUserMessages(2));
        }

        // ----------------------------- SoftDeleteContent + Moderation -----------------------------

        [Fact]
        public async Task SoftDeleteContent_InvalidType_BadRequest()
        {
            Assert.IsType<BadRequestObjectResult>(await Make().SoftDeleteContent("banana", 1));
        }

        [Fact]
        public async Task SoftDeleteContent_NotFound_And_Success()
        {
            FakeAdminContentService missing = new() { SoftDeleteResult = false };
            Assert.IsType<NotFoundObjectResult>(await Make(content: missing).SoftDeleteContent("topic", 1));

            RecordingAuditLogger audit = new();
            Assert.IsType<OkObjectResult>(await Make(content: new FakeAdminContentService(), audit: audit).SoftDeleteContent("comment", 1));
            Assert.Contains(audit.Entries, e => e.action == "ADMIN_COMMENT_SOFT_DELETED");
        }

        [Fact]
        public async Task Moderation_ReturnsOk()
        {
            ControllerTestHelpers.OkValue<AdminModerationDashboard>(await Make().Moderation());
        }
    }
}
