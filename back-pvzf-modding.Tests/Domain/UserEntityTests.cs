using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Users;
using Xunit;

namespace BoilerplateJWT.Tests.DomainLayer
{
    /// <summary>
    /// Tests des mutations de profil de l'entité <see cref="User"/> : champs ignorés quand vides,
    /// normalisation d'email + invalidation de la vérification, et re-hash bcrypt du mot de passe.
    /// </summary>
    public class UserEntityTests
    {
        private static User NewUser() => new()
        {
            Email = "old@test.local",
            Slug = "old",
            Username = "old",
            Password = "hash",
            IsVerified = true
        };

        // ----------------------------- UpdateProfile -----------------------------

        [Fact]
        public void UpdateProfile_AllFieldsEmpty_ChangesNothing()
        {
            User user = NewUser();
            user.UpdateProfile(new UpdateUserRequest(null, null, null));

            Assert.Equal("old", user.Username);
            Assert.Equal("old@test.local", user.Email);
            Assert.Equal("hash", user.Password);
            Assert.True(user.IsVerified);
        }

        [Fact]
        public void UpdateProfile_WhitespaceUsername_Ignored()
        {
            User user = NewUser();
            user.UpdateProfile(new UpdateUserRequest("   ", null, null));
            Assert.Equal("old", user.Username);
        }

        [Fact]
        public void UpdateProfile_NewUsername_Applied()
        {
            User user = NewUser();
            user.UpdateProfile(new UpdateUserRequest("Nouveau", null, null));
            Assert.Equal("Nouveau", user.Username);
        }

        [Fact]
        public void UpdateProfile_NewEmail_NormalizedAndUnverifies()
        {
            User user = NewUser();
            user.UpdateProfile(new UpdateUserRequest(null, null, "  New@Test.LOCAL "));

            Assert.Equal("new@test.local", user.Email); // normalisé (trim + minuscule)
            Assert.False(user.IsVerified);              // re-vérification exigée
        }

        [Fact]
        public void UpdateProfile_NewPassword_IsBcryptHashed()
        {
            User user = NewUser();
            user.UpdateProfile(new UpdateUserRequest(null, "S3cret!pass", null));

            Assert.NotEqual("S3cret!pass", user.Password);
            Assert.True(BCrypt.Net.BCrypt.Verify("S3cret!pass", user.Password));
        }

        // ----------------------------- UpdateProfileAdmin -----------------------------

        [Fact]
        public void UpdateProfileAdmin_AllFieldsEmpty_ChangesNothing()
        {
            User user = NewUser();
            user.UpdateProfileAdmin(new UpdateUserAdminRequest(null, null, null));

            Assert.Equal("old", user.Username);
            Assert.Equal("old@test.local", user.Email);
            Assert.Equal("hash", user.Password);
        }

        [Fact]
        public void UpdateProfileAdmin_AllFields_Applied()
        {
            User user = NewUser();
            user.UpdateProfileAdmin(new UpdateUserAdminRequest("Admin", "An0ther!pass", "ADMIN@x.io"));

            Assert.Equal("Admin", user.Username);
            Assert.Equal("admin@x.io", user.Email);
            Assert.False(user.IsVerified);
            Assert.True(BCrypt.Net.BCrypt.Verify("An0ther!pass", user.Password));
        }
    }
}
