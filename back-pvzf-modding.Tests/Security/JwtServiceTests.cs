using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    public class JwtServiceTests
    {
        private const string Key = "this-is-a-sufficiently-long-test-signing-key-256bits!!";
        private const string Issuer = "pvzf-test";
        private const string Audience = "pvzf-aud";

        private static JwtService NewService() => new(Key, Issuer, Audience);

        private static User NewUser() => new()
        {
            Id = 123,
            Email = "user@test.local",
            Slug = "user-slug",
            Password = "hash",
            Role = Roles.Moddeur,
            PreferredLanguage = "fr"
        };

        [Theory]
        [InlineData(null, "iss", "aud")]
        [InlineData("", "iss", "aud")]
        [InlineData("   ", "iss", "aud")]
        [InlineData("key", null, "aud")]
        [InlineData("key", "", "aud")]
        [InlineData("key", "iss", null)]
        [InlineData("key", "iss", "")]
        public void Ctor_MissingArgs_Throws(string? key, string? issuer, string? audience) =>
            Assert.Throws<ArgumentException>(() => new JwtService(key!, issuer!, audience!));

        [Fact]
        public void GenerateToken_ProducesParseableJwt()
        {
            string jwt = NewService().GenerateToken(NewUser());

            Assert.False(string.IsNullOrWhiteSpace(jwt));
            Assert.True(new JwtSecurityTokenHandler().CanReadToken(jwt));
        }

        [Fact]
        public void GenerateToken_EmbedsExpectedClaims()
        {
            User user = NewUser();
            JwtSecurityToken token = new JwtSecurityTokenHandler()
                .ReadJwtToken(NewService().GenerateToken(user));

            // Les claims .NET sont écrits sous leur nom JWT court (nameid / email / role).
            Assert.Equal(user.Id.ToString(),
                token.Claims.First(c => c.Type == JwtRegisteredClaimNames.NameId).Value);
            Assert.Equal(user.Email,
                token.Claims.First(c => c.Type == JwtRegisteredClaimNames.Email).Value);
            Assert.Equal(user.Role,
                token.Claims.First(c => c.Type == "role").Value);
            Assert.Equal(user.Slug,
                token.Claims.First(c => c.Type == JwtService.SlugClaim).Value);
            Assert.Equal(user.PreferredLanguage,
                token.Claims.First(c => c.Type == JwtService.LangClaim).Value);
        }

        [Fact]
        public void GenerateToken_SetsIssuerAudienceAndExpiry()
        {
            JwtSecurityToken token = new JwtSecurityTokenHandler()
                .ReadJwtToken(NewService().GenerateToken(NewUser()));

            Assert.Equal(Issuer, token.Issuer);
            Assert.Contains(Audience, token.Audiences);
            // ~5 min de validité
            Assert.True(token.ValidTo > DateTime.UtcNow.AddMinutes(4));
            Assert.True(token.ValidTo <= DateTime.UtcNow.AddMinutes(6));
        }

        [Fact]
        public void GenerateToken_IsValidatableWithSigningKey()
        {
            string jwt = NewService().GenerateToken(NewUser());

            TokenValidationParameters tvp = new()
            {
                ValidateIssuer = true,
                ValidIssuer = Issuer,
                ValidateAudience = true,
                ValidAudience = Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            ClaimsPrincipal principal = new JwtSecurityTokenHandler()
                .ValidateToken(jwt, tvp, out _);

            Assert.Equal("123", principal.GetUserId().ToString());
        }

        [Fact]
        public void GenerateToken_WrongKey_FailsValidation()
        {
            string jwt = NewService().GenerateToken(NewUser());

            TokenValidationParameters tvp = new()
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes("a-completely-different-256bit-key-value-for-test!!")),
                ValidateLifetime = false
            };

            Assert.ThrowsAny<SecurityTokenException>(
                () => new JwtSecurityTokenHandler().ValidateToken(jwt, tvp, out _));
        }
    }
}
