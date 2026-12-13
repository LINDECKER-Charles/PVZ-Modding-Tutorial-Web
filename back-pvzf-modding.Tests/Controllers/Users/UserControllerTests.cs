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
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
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

            /// <summary>Clé d'identité reçue par le dernier appel (id du JWT, jamais le slug).</summary>
            public int? LastUserId;

            public Task<User?> GetByIdAsync(int userId, CancellationToken ct = default) { LastUserId = userId; return Task.FromResult(User); }
            public Task<UpdateProfileResult> UpdateProfileAsync(int userId, UpdateUserRequest request, CancellationToken ct = default) => Task.FromResult(ProfileResult);
            public Task<bool> DeleteAsync(int userId, CancellationToken ct = default) => Task.FromResult(DeleteResult);
            public Task<UpdateSlugResult> UpdateSlugAsync(int userId, UpdateSlugRequest request, CancellationToken ct = default) => Task.FromResult(SlugResult);
            public Task<UpdateVisibilityResult> UpdateVisibilityAsync(int userId, bool isPublic, CancellationToken ct = default) => Task.FromResult(VisibilityResult);
            public Task<UpdateLanguageResult> UpdateLanguageAsync(int userId, string? language, CancellationToken ct = default) => Task.FromResult(LanguageResult);
            public Task<PublicProfileResult> GetPublicProfileAsync(string slug, CancellationToken ct = default) => Task.FromResult(PublicProfile);
            public Task<User?> GetPublicUserAsync(string slug, CancellationToken ct = default) => Task.FromResult(PublicUser);
            public Task<bool> UpdatePdpPathAsync(int userId, string filePath, CancellationToken ct = default) => Task.FromResult(UpdatePdpResult);
            public Task<SendVerificationResult> SendVerificationEmailAsync(int userId, CancellationToken ct = default) => Task.FromResult(SendVerification);
            public Task<VerifyEmailResult> VerifyEmailAsync(string? token, CancellationToken ct = default) => Task.FromResult(VerifyResult);
        }

        private sealed class FakeUserUploadService : IUserUploadService
        {
            public AvatarUploadResult Result = new("uploads/avatar.webp", new List<int> { 64, 128 }, 256, 256);
            public bool Rejects;
            public List<string?> Deleted { get; } = new();

            public Task<AvatarUploadResult> UpdatePdpAsync(IFormFile file, User user) =>
                Rejects ? throw new ArgumentException("Fichier refusé.") : Task.FromResult(Result);

            public Task DeletePdpAsync(string? pdpPath)
            {
                Deleted.Add(pdpPath);
                return Task.CompletedTask;
            }
        }

        private sealed class FakeImageProcessingService : IImageProcessingService
        {
            /// <summary>Chemin renvoyé par <see cref="GetOrCreateVariantAsync"/> ; null = échec (repli original).</summary>
            public string? VariantResult;
            public readonly List<(string Path, int MaxDimension)> Calls = new();

            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath) =>
                Task.FromResult(new ImageDerivativesResult(relativeOriginalPath, string.Empty, 0, 0));

            public Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath, IReadOnlyCollection<int> targetWidths) =>
                Task.FromResult(new ImageDerivativesResult(relativeOriginalPath, string.Empty, 0, 0));

            public Task<string?> GetOrCreateVariantAsync(string relativeOriginalPath, int maxDimension)
            {
                Calls.Add((relativeOriginalPath, maxDimension));
                return Task.FromResult(VariantResult);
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

        private static User SampleUser(string? pdp = null) => new()
        {
            Id = 3, Email = "a@b.com", Username = "user", Slug = "user", Password = "x",
            Role = Roles.User, PdpPath = pdp
        };

        private static UserController Make(
            FakeUserAccountService account,
            FakeUserUploadService? upload = null,
            FakeImageProcessingService? images = null,
            IWebHostEnvironment? env = null)
        {
            UserController controller = new(
                account,
                upload ?? new FakeUserUploadService(),
                images ?? new FakeImageProcessingService(),
                env ?? new FakeWebHostEnvironment());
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
        public async Task GetMe_ResolvesAccountByUserIdClaim_NotByStaleSlugClaim()
        {
            FakeUserAccountService found = new() { User = SampleUser() };
            UserController controller = Make(found);
            controller.WithUser(new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "3"),
                new Claim(ClaimTypes.Role, Roles.User),
                new Claim(JwtService.SlugClaim, "slug-before-rename")
            }, "test")));

            Assert.IsType<OkObjectResult>(await controller.GetMe());
            Assert.Equal(3, found.LastUserId);
        }

        [Theory]
        [InlineData("public/assets/placeholder.png", false)]
        [InlineData("uploads/users/3/avatar/3_pdp.webp", true)]
        public async Task GetMe_ExposesHasAvatar(string pdpPath, bool expected)
        {
            FakeUserAccountService found = new() { User = SampleUser(pdpPath) };
            OkObjectResult ok = Assert.IsType<OkObjectResult>(await Make(found).GetMe());
            Assert.Equal(expected, (bool)ok.Value!.GetType().GetProperty("HasAvatar")!.GetValue(ok.Value)!);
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

        // --- Avatars : vignette par défaut, snapping ?w=, ?size=full, cache HTTP + 304 (FIX-12 P2-L1) ---

        /// <summary>wwwroot temporaire dédié au test (à supprimer en finally).</summary>
        private static (FakeWebHostEnvironment Env, string Root) MakeWebRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "pvzf-pdp-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return (new FakeWebHostEnvironment { WebRootPath = root }, root);
        }

        private static void WriteFile(string root, string relative)
        {
            string full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, new byte[] { 1, 2, 3 });
        }

        /// <summary>
        /// Exécute un <see cref="PhysicalFileResult"/> avec le vrai executor MVC pour matérialiser
        /// les en-têtes (ETag/Last-Modified) et le traitement des requêtes conditionnelles (304).
        /// </summary>
        private static async Task ExecuteAsync(IActionResult result, HttpContext ctx)
        {
            ServiceCollection services = new();
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
            services.AddSingleton<IActionResultExecutor<PhysicalFileResult>, PhysicalFileResultExecutor>();
            ctx.RequestServices = services.BuildServiceProvider();
            ctx.Response.Body = new MemoryStream();
            await result.ExecuteResultAsync(new ActionContext(ctx, new RouteData(), new ActionDescriptor()));
        }

        [Fact]
        public async Task GetPublicPdp_Default_ServesThumbnailVariant_WithPublicCacheHeaders()
        {
            (FakeWebHostEnvironment env, string root) = MakeWebRoot();
            try
            {
                const string stored = "uploads/users/3/avatar/3_pdp.png";
                const string variant = "uploads/users/3/avatar/3_pdp.128.webp";
                WriteFile(root, variant);

                FakeUserAccountService svc = new() { PublicUser = SampleUser(pdp: stored) };
                FakeImageProcessingService images = new() { VariantResult = variant };
                UserController controller = Make(svc, images: images, env: env);

                PhysicalFileResult file = Assert.IsType<PhysicalFileResult>(await controller.GetPublicPdp("slug"));

                Assert.EndsWith("3_pdp.128.webp", file.FileName);
                Assert.Equal("image/webp", file.ContentType);
                Assert.NotNull(file.EntityTag);   // validation conditionnelle activée
                Assert.NotNull(file.LastModified);
                Assert.Equal("public, max-age=86400", controller.Response.Headers.CacheControl.ToString());

                (string path, int dimension) = Assert.Single(images.Calls);
                Assert.Equal(stored, path);
                Assert.Equal(128, dimension); // vignette par défaut (vignettes forum/listes)
            }
            finally { Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public async Task GetPublicPdp_SizeFull_ServesStoredFile_WithoutVariantResolution()
        {
            (FakeWebHostEnvironment env, string root) = MakeWebRoot();
            try
            {
                const string stored = "uploads/users/3/avatar/3_pdp.png";
                WriteFile(root, stored);

                FakeUserAccountService svc = new() { PublicUser = SampleUser(pdp: stored) };
                FakeImageProcessingService images = new();
                UserController controller = Make(svc, images: images, env: env);

                PhysicalFileResult file = Assert.IsType<PhysicalFileResult>(
                    await controller.GetPublicPdp("slug", w: null, size: "full"));

                Assert.EndsWith("3_pdp.png", file.FileName);
                Assert.Empty(images.Calls); // plein format : aucune résolution de dérivé
            }
            finally { Directory.Delete(root, recursive: true); }
        }

        [Theory]
        [InlineData(1, 32)]
        [InlineData(32, 32)]
        [InlineData(33, 64)]
        [InlineData(100, 128)]
        [InlineData(256, 256)]
        [InlineData(9999, 256)] // plafonné au max de l'échelle : pas de dérivé arbitraire
        public async Task GetPublicPdp_SnapsRequestedWidth_ToServedLadder(int requested, int expected)
        {
            FakeUserAccountService svc = new() { PublicUser = SampleUser(pdp: "uploads/a.png") };
            FakeImageProcessingService images = new();

            await Make(svc, images: images).GetPublicPdp("slug", w: requested);

            Assert.Equal(expected, Assert.Single(images.Calls).MaxDimension);
        }

        [Fact]
        public async Task GetPublicPdp_VariantResolutionFails_FallsBackToStoredOriginal()
        {
            (FakeWebHostEnvironment env, string root) = MakeWebRoot();
            try
            {
                const string stored = "uploads/users/3/avatar/3_pdp.png";
                WriteFile(root, stored);

                FakeUserAccountService svc = new() { PublicUser = SampleUser(pdp: stored) };
                FakeImageProcessingService images = new() { VariantResult = null }; // échec de génération
                UserController controller = Make(svc, images: images, env: env);

                PhysicalFileResult file = Assert.IsType<PhysicalFileResult>(await controller.GetPublicPdp("slug"));
                Assert.EndsWith("3_pdp.png", file.FileName); // on sert l'original plutôt que d'échouer
            }
            finally { Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public async Task GetUserPdp_DefaultsToFullSize_WithPrivateCacheControl()
        {
            (FakeWebHostEnvironment env, string root) = MakeWebRoot();
            try
            {
                const string stored = "uploads/users/3/avatar/3_pdp.webp";
                WriteFile(root, stored);

                FakeUserAccountService svc = new() { User = SampleUser(pdp: stored) };
                FakeImageProcessingService images = new();
                UserController controller = Make(svc, images: images, env: env);

                PhysicalFileResult file = Assert.IsType<PhysicalFileResult>(await controller.GetUserPdp());

                Assert.EndsWith("3_pdp.webp", file.FileName);
                Assert.Empty(images.Calls); // comportement historique conservé : plein format
                Assert.Equal("private, no-cache", controller.Response.Headers.CacheControl.ToString());
            }
            finally { Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public async Task GetUserPdp_WithWidth_ResolvesSnappedVariant()
        {
            FakeUserAccountService svc = new() { User = SampleUser(pdp: "uploads/a.webp") };
            FakeImageProcessingService images = new();

            await Make(svc, images: images).GetUserPdp(w: 64);

            Assert.Equal(64, Assert.Single(images.Calls).MaxDimension);
        }

        [Fact]
        public async Task GetPublicPdp_ConditionalRequest_Returns304WithoutBody()
        {
            (FakeWebHostEnvironment env, string root) = MakeWebRoot();
            try
            {
                const string stored = "uploads/users/3/avatar/3_pdp.png";
                WriteFile(root, stored);
                FakeUserAccountService svc = new() { PublicUser = SampleUser(pdp: stored) };

                // 1er GET : 200 avec ETag exposé.
                UserController first = Make(svc, env: env);
                first.HttpContext.Request.Method = HttpMethods.Get;
                await ExecuteAsync(await first.GetPublicPdp("slug", size: "full"), first.HttpContext);
                string etag = first.Response.Headers.ETag.ToString();
                Assert.Equal(StatusCodes.Status200OK, first.Response.StatusCode);
                Assert.False(string.IsNullOrEmpty(etag));

                // 2e GET conditionnel If-None-Match : 304 sans corps.
                UserController second = Make(svc, env: env);
                second.HttpContext.Request.Method = HttpMethods.Get;
                second.HttpContext.Request.Headers.IfNoneMatch = etag;
                await ExecuteAsync(await second.GetPublicPdp("slug", size: "full"), second.HttpContext);

                Assert.Equal(StatusCodes.Status304NotModified, second.Response.StatusCode);
                Assert.Equal(0, second.Response.Body.Length);
            }
            finally { Directory.Delete(root, recursive: true); }
        }

        [Fact]
        public async Task UploadFile_UserNotFound_Returns404()
        {
            byte[] bytes = { 1, 2, 3 };
            IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "a.png");
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService()).UploadFile(file));
        }

        [Fact]
        public async Task UploadFile_Success_ReturnsOk_AndReleasesThePreviousAvatarAfterSaving()
        {
            byte[] bytes = { 1, 2, 3 };
            IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "a.png");
            User user = SampleUser();
            user.PdpPath = "uploads/users/3/avatar/3_pdp_old.webp";
            FakeUserAccountService svc = new() { User = user };
            FakeUserUploadService upload = new();

            Assert.IsType<OkObjectResult>(await Make(svc, upload).UploadFile(file));
            Assert.Equal(new[] { "uploads/users/3/avatar/3_pdp_old.webp" }, upload.Deleted);
        }

        [Fact]
        public async Task UploadFile_UpdatePathFails_Returns404_AndDropsTheNewAvatar()
        {
            byte[] bytes = { 1, 2, 3 };
            IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "a.png");
            User user = SampleUser();
            user.PdpPath = "uploads/users/3/avatar/3_pdp_old.webp";
            FakeUserAccountService svc = new() { User = user, UpdatePdpResult = false };
            FakeUserUploadService upload = new();

            Assert.IsType<NotFoundObjectResult>(await Make(svc, upload).UploadFile(file));
            Assert.Equal(new[] { "uploads/avatar.webp" }, upload.Deleted);
        }

        [Fact]
        public async Task UploadFile_RejectedFile_KeepsTheCurrentAvatar()
        {
            byte[] bytes = { 1, 2, 3 };
            IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "a.png");
            User user = SampleUser();
            user.PdpPath = "uploads/users/3/avatar/3_pdp_old.webp";
            FakeUserUploadService upload = new() { Rejects = true };

            await Assert.ThrowsAsync<ArgumentException>(() => Make(new() { User = user }, upload).UploadFile(file));
            Assert.Empty(upload.Deleted);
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
            Assert.IsType<OkObjectResult>(await Make(new FakeUserAccountService()).VerifyEmail(new VerifyEmailRequest("tok")));
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeUserAccountService { VerifyResult = VerifyEmailResult.Invalid() }).VerifyEmail(new VerifyEmailRequest("tok")));
            Assert.IsType<BadRequestObjectResult>(await Make(new FakeUserAccountService { VerifyResult = VerifyEmailResult.Expired() }).VerifyEmail(new VerifyEmailRequest("tok")));
            Assert.IsType<NotFoundObjectResult>(await Make(new FakeUserAccountService { VerifyResult = VerifyEmailResult.UserMissing() }).VerifyEmail(new VerifyEmailRequest("tok")));
        }
    }
}
