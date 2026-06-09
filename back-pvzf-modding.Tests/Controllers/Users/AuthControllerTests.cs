using System.Security.Claims;
using BoilerplateJWT.API_Layer.Controllers.Users;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Users
{
    public class AuthControllerTests
    {
        private sealed class FakeAuthService : IAuthService
        {
            public AuthResult LoginResult = AuthResult.Ok(new AuthTokens(3, Roles.User, "access", "refresh"));
            public AuthResult RefreshResult = AuthResult.Ok(new AuthTokens(3, Roles.User, "access", "refresh"));
            public AuthResult RegisterResult = AuthResult.Ok(new AuthTokens(3, Roles.User, "access", "refresh"));
            public bool LogoutCalled;

            public Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default) => Task.FromResult(LoginResult);
            public Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken ct = default) => Task.FromResult(RefreshResult);
            public Task LogoutAsync(string? refreshToken, CancellationToken ct = default) { LogoutCalled = true; return Task.CompletedTask; }
            public Task<AuthResult> RegisterAsync(RegisterRequest request, string? acceptLanguageHeader, CancellationToken ct = default) => Task.FromResult(RegisterResult);
        }

        private sealed class FakeWebHostEnvironment : IWebHostEnvironment
        {
            public string EnvironmentName { get; set; } = "Development";
            public string ApplicationName { get; set; } = "test";
            public string WebRootPath { get; set; } = "";
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; } = "";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        private static AuthController Make(FakeAuthService svc, ClaimsPrincipal? user = null, string env = "Development")
        {
            AuthController controller = new(svc, new FakeWebHostEnvironment { EnvironmentName = env });
            DefaultHttpContext ctx = new();
            ctx.User = user ?? ControllerTestHelpers.MakePrincipal(3, Roles.User);
            controller.ControllerContext = new ControllerContext { HttpContext = ctx };
            return controller;
        }

        [Fact]
        public void GetMe_ReturnsEmailAndRole()
        {
            ClaimsPrincipal principal = new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Email, "a@b.com"),
                new Claim(ClaimTypes.Role, Roles.Admin)
            }, "test"));

            IActionResult result = Make(new FakeAuthService(), principal).GetMe();
            object body = ControllerTestHelpers.OkBody(result);
            Assert.Equal("a@b.com", body.GetType().GetProperty("email")!.GetValue(body));
            Assert.Equal(Roles.Admin, body.GetType().GetProperty("role")!.GetValue(body));
        }

        [Fact]
        public async Task Login_Success_SetsCookies_ReturnsRole()
        {
            FakeAuthService svc = new();
            AuthController controller = Make(svc);

            IActionResult result = await controller.Login(new LoginRequest("a@b.com", "pw"));

            object body = ControllerTestHelpers.OkBody(result);
            Assert.Equal(Roles.User, body.GetType().GetProperty("role")!.GetValue(body));
            Assert.True(controller.Response.Headers.ContainsKey("Set-Cookie"));
        }

        [Fact]
        public async Task Login_Failure_ReturnsUnauthorized()
        {
            FakeAuthService svc = new() { LoginResult = AuthResult.Fail("bad") };
            Assert.IsType<UnauthorizedObjectResult>(await Make(svc).Login(new LoginRequest("a@b.com", "pw")));
        }

        [Fact]
        public async Task Refresh_Success_And_Failure()
        {
            ControllerTestHelpers.OkBody(await Make(new FakeAuthService()).Refresh());
            FakeAuthService fail = new() { RefreshResult = AuthResult.Fail("expired") };
            Assert.IsType<UnauthorizedObjectResult>(await Make(fail).Refresh());
        }

        [Fact]
        public async Task Register_Success_And_Failure()
        {
            ControllerTestHelpers.OkBody(await Make(new FakeAuthService()).Register(new RegisterRequest("a@b.com", "password123", "user")));
            FakeAuthService fail = new() { RegisterResult = AuthResult.Fail("taken") };
            Assert.IsType<BadRequestObjectResult>(await Make(fail).Register(new RegisterRequest("a@b.com", "password123", "user")));
        }

        [Fact]
        public async Task Logout_ReturnsOk_AndInvokesService()
        {
            FakeAuthService svc = new();
            IActionResult result = await Make(svc).Logout();
            Assert.IsType<OkObjectResult>(result);
            Assert.True(svc.LogoutCalled);
        }

        [Fact]
        public async Task Login_Production_SetsSecureCookies()
        {
            FakeAuthService svc = new();
            AuthController controller = Make(svc, env: "Production");
            await controller.Login(new LoginRequest("a@b.com", "pw"));
            string setCookie = controller.Response.Headers.SetCookie.ToString();
            Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        }
    }
}
