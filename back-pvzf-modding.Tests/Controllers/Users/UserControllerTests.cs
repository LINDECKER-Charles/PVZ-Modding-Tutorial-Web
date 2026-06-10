using System.Security.Claims;
using BoilerplateJWT.API_Layer.Controllers.Users;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Users
{
    public class UserControllerTests
    {
        private sealed class FakeUserAccountService : IUserAccountService
        {
            public User? User;
            public UpdateProfileResult ProfileResult = UpdateProfileResult.Updated(false, 3, "a@b.com");
            public bool DeleteResult = true;
            public UpdateSlugResult SlugResult = UpdateSlugResult.Ok("new-slug");
            public UpdateVisibilityResult VisibilityResult = UpdateVisibilityResult.Updated(true);
            public UpdateLanguageResult LanguageResult = UpdateLanguageResult.Updated("fr");
            public PublicProfileResult PublicProfile = PublicProfileResult.Found(new("slug", "user", null, DateTime.UtcNow, null, 0, Roles.User));
            public User? PublicUser;
            public bool UpdatePdpResult = true;
            public SendVerificationResult SendVerification = SendVerificationResult.Queued();
            public VerifyEmailResult VerifyResult = VerifyEmailResult.Ok();

            public Task<User?> GetBySlugAsync(string? slug, CancellationToken ct = default) => Task.FromResult(User);
            public Task<UpdateProfileResult> UpdateProfileAsync(string? slug, UpdateUserRequest request, CancellationToken ct = default) => Task.FromResult(ProfileResult);
            public Task<bool> DeleteAsync(string? slug, CancellationToken ct = default) => Task.FromResult(DeleteResult);
            public Task<UpdateSlugResult> UpdateSlugAsync(string? slug, UpdateSlugRequest request, CancellationToken ct = default) => Task.FromResult(SlugResult);
            public Task<UpdateVisibilityResult> UpdateVisibilityAsync(string? slug, bool isPublic, CancellationToken ct = default) => Task.FromResult(VisibilityResult);
            public Task<UpdateLanguageResult> UpdateLanguageAsync(string? slug, string? language, CancellationToken ct = default) => Task.FromResult(LanguageResult);
            public Task<PublicProfileResult> GetPublicProfileAsync(string slug, CancellationToken ct = default) => Task.FromResult(PublicProfile);
            public Task<User?> GetPublicUserAsync(string slug, CancellationToken ct = default) => Task.FromResult(PublicUser);
            public Task<bool> UpdatePdpPathAsync(string? slug, string filePath, CancellationToken ct = default) => Task.FromResult(UpdatePdpResult);
            public Task<SendVerificationResult> SendVerificationEmailAsync(string? slug, CancellationToken ct = default) => Task.FromResult(SendVerification);
            public Task<VerifyEmailResult> VerifyEmailAsync(string? token, CancellationToken ct = default) => Task.FromResult(VerifyResult);
        }

        private sealed class FakeUserUploadService : IUserUploadService
        {
            public AvatarUploadResult Result = new("uploads/avatar.webp", new List<int> { 64, 128 }, 256, 256);
            public Task<AvatarUploadResult> UpdatePdpAsync(IFormFile file, User user) => Task.FromResult(Result);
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

        private static User SampleUser(string? pdp = null) => new()
        {
            Id = 3, Email = "a@b.com", Username = "user", Slug = "user", Password = "x",
            Role = Roles.User, PdpPath = pdp
        };

        private static UserController Make(FakeUserAccountService account, FakeUserUploadService? upload = null)
        {
            UserController controller = new(account, upload ?? new FakeUserUploadService(), new FakeWebHostEnvironment());
            ClaimsPrincipal principal = new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "3"),
                new Claim(ClaimTypes.Role, Roles.User),
                new Claim(JwtService.SlugClaim, "user")
            }, "test"));
            controller.WithUser(principal);
            return controller;
        }

        [Fact]
        public async Task GetMe_NotFound_And_Found()
        {
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService()).GetMe());
            FakeUserAccountService found = new() { User = SampleUser() };
            Assert.IsType<OkObjectResult>(await Make(found).GetMe());
        }

        [Fact]
        public async Task PatchUser_Statuses()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).PatchUser(new UpdateUserRequest(null, null, null)));

            FakeUserAccountService invalid = new() { ProfileResult = UpdateProfileResult.InvalidPassword("weak") };
            Assert.IsType<BadRequestObjectResult>(await Make(invalid).PatchUser(new UpdateUserRequest(null, "x", null)));

            FakeUserAccountService missing = new() { ProfileResult = UpdateProfileResult.NotFound() };
            Assert.IsType<NotFoundObjectResult>(await Make(missing).PatchUser(new UpdateUserRequest(null, null, null)));

            FakeUserAccountService conflict = new() { ProfileResult = UpdateProfileResult.EmailConflict() };
            Assert.IsType<BadRequestObjectResult>(await Make(conflict).PatchUser(new UpdateUserRequest(null, null, "x@y.com")));
        }

        [Fact]
        public async Task PatchUser_PasswordChanged_DeletesCookies()
        {
            FakeUserAccountService svc = new() { ProfileResult = UpdateProfileResult.Updated(passwordChanged: true, 3, "a@b.com") };
            UserController controller = Make(svc);
            await controller.PatchUser(new UpdateUserRequest(null, "newsecret123", null));
            Assert.True(controller.Response.Headers.ContainsKey("Set-Cookie"));
        }

        [Fact]
        public async Task DeleteUser_Success_And_NotFound()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).DeleteUser());
            FakeUserAccountService missing = new() { DeleteResult = false };
            Assert.IsType<NotFoundObjectResult>(await Make(missing).DeleteUser());
        }

        [Fact]
        public async Task PatchSlug_AllStatuses()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).PatchSlug(new UpdateSlugRequest("abc")));
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService { SlugResult = UpdateSlugResult.NotFound() }).PatchSlug(new UpdateSlugRequest("abc")));
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeUserAccountService { SlugResult = UpdateSlugResult.BadRequest("bad") }).PatchSlug(new UpdateSlugRequest("abc")));
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeUserAccountService { SlugResult = UpdateSlugResult.Cooldown("wait", DateTime.UtcNow) }).PatchSlug(new UpdateSlugRequest("abc")));
            Assert.IsType<ConflictObjectResult>(await Make(new FakeUserAccountService { SlugResult = UpdateSlugResult.Conflict("taken") }).PatchSlug(new UpdateSlugRequest("abc")));
        }

        [Fact]
        public async Task PatchVisibility_Success_And_NotFound()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).PatchVisibility(new UpdateVisibilityRequest(true)));
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService { VisibilityResult = UpdateVisibilityResult.NotFound() }).PatchVisibility(new UpdateVisibilityRequest(false)));
        }

        [Fact]
        public async Task PatchLanguage_Statuses()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).PatchLanguage(new UpdateLanguageRequest("fr")));
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeUserAccountService { LanguageResult = UpdateLanguageResult.NotSupported() }).PatchLanguage(new UpdateLanguageRequest("xx")));
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService { LanguageResult = UpdateLanguageResult.NotFound() }).PatchLanguage(new UpdateLanguageRequest("fr")));
        }

        [Fact]
        public async Task GetPublicProfile_Found_Private_NotFound()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).GetPublicProfile("slug"));

            // Profil privé -> 403 ProblemDetails (distinct du 404 introuvable).
            IActionResult priv = await Make(new FakeUserAccountService { PublicProfile = PublicProfileResult.Private() }).GetPublicProfile("slug");
            ObjectResult privResult = Assert.IsType<ObjectResult>(priv);
            Assert.Equal(StatusCodes.Status403Forbidden, privResult.StatusCode);
            Assert.IsType<ProblemDetails>(privResult.Value);

            // Slug inexistant -> 404 ProblemDetails.
            IActionResult missing = await Make(new FakeUserAccountService { PublicProfile = PublicProfileResult.NotFound() }).GetPublicProfile("slug");
            ObjectResult missingResult = Assert.IsType<ObjectResult>(missing);
            Assert.Equal(StatusCodes.Status404NotFound, missingResult.StatusCode);
            Assert.IsType<ProblemDetails>(missingResult.Value);
        }

        [Fact]
        public async Task GetPublicPdp_NotFound_WhenNoUserOrNoPdp()
        {
            Assert.IsType<NotFoundResult>(await Make(new FakeUserAccountService()).GetPublicPdp("slug"));
            FakeUserAccountService noPdp = new() { PublicUser = SampleUser(pdp: null) };
            Assert.IsType<NotFoundResult>(await Make(noPdp).GetPublicPdp("slug"));
        }

        [Fact]
        public async Task GetPublicPdp_FileMissing_ReturnsNotFound()
        {
            FakeUserAccountService svc = new() { PublicUser = SampleUser(pdp: "uploads/does-not-exist.webp") };
            Assert.IsType<NotFoundResult>(await Make(svc).GetPublicPdp("slug"));
        }

        [Fact]
        public async Task GetUserPdp_NotFound_WhenNoUserOrNoPdp()
        {
            Assert.IsType<NotFoundResult>(await Make(new FakeUserAccountService()).GetUserPdp());
            FakeUserAccountService noPdp = new() { User = SampleUser(pdp: null) };
            Assert.IsType<NotFoundResult>(await Make(noPdp).GetUserPdp());
        }

        [Fact]
        public async Task UploadFile_UserNotFound_Returns404()
        {
            byte[] bytes = { 1, 2, 3 };
            IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "a.png");
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService()).UploadFile(file));
        }

        [Fact]
        public async Task UploadFile_Success_ReturnsOk()
        {
            byte[] bytes = { 1, 2, 3 };
            IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "a.png");
            FakeUserAccountService svc = new() { User = SampleUser() };
            Assert.IsType<OkObjectResult>(await Make(svc).UploadFile(file));
        }

        [Fact]
        public async Task UploadFile_UpdatePathFails_Returns404()
        {
            byte[] bytes = { 1, 2, 3 };
            IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "a.png");
            FakeUserAccountService svc = new() { User = SampleUser(), UpdatePdpResult = false };
            Assert.IsType<NotFoundObjectResult>(await Make(svc).UploadFile(file));
        }

        [Fact]
        public async Task SendVerificationEmail_Statuses()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).SendVerificationEmail());
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService { SendVerification = SendVerificationResult.NotFound() }).SendVerificationEmail());
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeUserAccountService { SendVerification = SendVerificationResult.AlreadyVerified() }).SendVerificationEmail());
        }

        [Fact]
        public async Task VerifyEmail_Statuses()
        {
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).VerifyEmail("tok"));
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeUserAccountService { VerifyResult = VerifyEmailResult.Invalid() }).VerifyEmail("tok"));
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeUserAccountService { VerifyResult = VerifyEmailResult.Expired() }).VerifyEmail("tok"));
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService { VerifyResult = VerifyEmailResult.UserMissing() }).VerifyEmail("tok"));
        }
    }
}
