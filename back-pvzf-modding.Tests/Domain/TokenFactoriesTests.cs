using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Xunit;

namespace BoilerplateJWT.Tests.DomainLayer
{
    public class TokenFactoriesTests
    {
        private static User NewUser(int id = 7) => new()
        {
            Id = id,
            Email = "u@test.local",
            Slug = "u",
            Password = "x"
        };

        // --- VerifyTokenFactory ---

        [Fact]
        public void CreateVerifyToken_StoresHashNotPlain()
        {
            User user = NewUser();
            (string plain, VerificationToken entity) = VerifyTokenFactory.CreateVerifyToken(user);

            Assert.Equal(32, plain.Length);                 // 128 bits -> 32 hex chars
            Assert.NotEqual(plain, entity.Token);            // jamais le plain en base
            Assert.Equal(TokenHasher.Hash(plain), entity.Token);
            Assert.Equal(user.Id, entity.UserId);
            Assert.Same(user, entity.User);
        }

        [Fact]
        public void CreateVerifyToken_IsRandomPerCall()
        {
            User user = NewUser();
            var a = VerifyTokenFactory.CreateVerifyToken(user);
            var b = VerifyTokenFactory.CreateVerifyToken(user);
            Assert.NotEqual(a.PlainToken, b.PlainToken);
        }

        // --- ResetTokenFactory ---

        [Fact]
        public void CreateResetToken_StoresHashNotPlain()
        {
            User user = NewUser(11);
            (string plain, ResetToken entity) = ResetTokenFactory.CreateResetToken(user);

            Assert.Equal(64, plain.Length);                 // 256 bits -> 64 hex chars
            Assert.NotEqual(plain, entity.Token);
            Assert.Equal(TokenHasher.Hash(plain), entity.Token);
            Assert.Equal(user.Id, entity.UserId);
            Assert.Same(user, entity.User);
        }

        [Fact]
        public void CreateResetToken_DefaultExpiry_IsInFuture()
        {
            (_, ResetToken entity) = ResetTokenFactory.CreateResetToken(NewUser());
            Assert.False(entity.IsExpired());
            Assert.True(entity.ExpirationDate > DateTime.UtcNow);
        }

        [Fact]
        public void CreateResetToken_IsRandomPerCall()
        {
            User user = NewUser();
            var a = ResetTokenFactory.CreateResetToken(user);
            var b = ResetTokenFactory.CreateResetToken(user);
            Assert.NotEqual(a.PlainToken, b.PlainToken);
            Assert.NotEqual(a.Entity.Token, b.Entity.Token);
        }
    }
}
