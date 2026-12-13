using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// Fabrique de chemins par utilisateur (feature 40) : construction <c>users/{id}/{cat}</c>,
    /// sous-bucket conversation, validation des identifiants (anti path-traversal), détection du schéma.
    /// </summary>
    public class UserUploadPathsTests
    {
        [Theory]
        [InlineData(UploadCategory.Avatar, "uploads/users/5/avatar")]
        [InlineData(UploadCategory.Forum, "uploads/users/5/forum")]
        [InlineData(UploadCategory.Lesson, "uploads/users/5/lesson")]
        [InlineData(UploadCategory.Messages, "uploads/users/5/messages")]
        public void For_BuildsPerUserCategoryPath(UploadCategory category, string expected)
        {
            Assert.Equal(expected, UserUploadPaths.For(5, category));
        }

        [Fact]
        public void ForMessages_SubBucketsByConversation()
        {
            Assert.Equal("uploads/users/5/messages/8", UserUploadPaths.ForMessages(5, 8));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void For_InvalidUserId_Throws(int userId)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => UserUploadPaths.For(userId, UploadCategory.Forum));
        }

        [Fact]
        public void ForMessages_InvalidConversation_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => UserUploadPaths.ForMessages(5, 0));
        }

        [Theory]
        [InlineData("uploads/users/5/forum/x.png", true)]
        [InlineData("/uploads/users/5/avatar/5_pdp.webp", true)]
        [InlineData("uploads/forum-media/x.png", false)]
        [InlineData("uploads/profile-pictures/5_pdp.webp", false)]
        [InlineData(null, false)]
        [InlineData("", false)]
        public void IsUserScoped_DetectsNewScheme(string? path, bool expected)
        {
            Assert.Equal(expected, UserUploadPaths.IsUserScoped(path));
        }

        [Theory]
        [InlineData("uploads/users/5/avatar/5_pdp.webp", true)]
        [InlineData("/uploads/users/5/avatar/5_pdp.webp", true)]
        [InlineData("uploads\\users\\5\\avatar\\5_pdp.webp", true)]
        [InlineData("uploads/profile-pictures/5_pdp.webp", true)]
        [InlineData("public/assets/placeholder.png", false)]
        [InlineData("uploads/users/5/forum/x.png", false)]
        [InlineData(null, false)]
        [InlineData("  ", false)]
        public void IsUploadedAvatar_OnlyRealUploads(string? path, bool expected)
        {
            Assert.Equal(expected, UserUploadPaths.IsUploadedAvatar(path));
        }

        [Fact]
        public void UserPreview_HasAvatar_FalseForDefaultPlaceholder()
        {
            string? placeholder = new User { Email = "a@b.c", Slug = "a", Password = "x" }.PdpPath;
            Assert.False(new UserPreview(1, "a", "a", placeholder, Roles.User, null).HasAvatar);
            Assert.True(new UserPreview(1, "a", "a", "uploads/users/1/avatar/1.webp", Roles.User, null).HasAvatar);
            Assert.False(new PublicProfileResponse("a", "a", placeholder, DateTime.UtcNow, null, 0, Roles.User).HasAvatar);
        }
    }
}
