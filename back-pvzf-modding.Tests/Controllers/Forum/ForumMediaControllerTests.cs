using BoilerplateJWT.API_Layer.Controllers.Forum;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Forum
{
    public class ForumMediaControllerTests
    {
        private sealed class FakeMediaUploadService : IForumMediaUploadService
        {
            public ForumMediaUploadResult Result = new("/media/x.webp", "srcset", 800, 600);
            public bool Called;
            public int LastUserId;
            public Task<ForumMediaUploadResult> UploadAsync(IFormFile file, int userId)
            {
                Called = true;
                LastUserId = userId;
                return Task.FromResult(Result);
            }
        }

        private static IFormFile MakeFile()
        {
            byte[] bytes = new byte[] { 1, 2, 3 };
            return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "img.png");
        }

        [Fact]
        public async Task UploadMedia_Banned_ReturnsForbid_AndDoesNotUpload()
        {
            FakeMediaUploadService svc = new();
            ForumMediaController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.Banned));

            IActionResult result = await controller.UploadMedia(MakeFile(), "alt");

            Assert.IsType<ForbidResult>(result);
            Assert.False(svc.Called);
        }

        [Fact]
        public async Task UploadMedia_AllowedUser_ReturnsOk_WithResponse()
        {
            FakeMediaUploadService svc = new();
            ForumMediaController controller = new(svc);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(3, Roles.User));

            IActionResult result = await controller.UploadMedia(MakeFile(), "my alt");

            ForumMediaUploadResponse body = ControllerTestHelpers.OkValue<ForumMediaUploadResponse>(result);
            Assert.Equal("/media/x.webp", body.Url);
            Assert.Equal("my alt", body.Alt);
            Assert.Equal(800, body.Width);
            Assert.True(svc.Called);
            Assert.Equal(3, svc.LastUserId); // userId de l'auteur threadé (feature 40)
        }
    }
}
