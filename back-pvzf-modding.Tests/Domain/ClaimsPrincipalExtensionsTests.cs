using System.Security.Claims;
using BoilerplateJWT.Domain.Authorization;
using Xunit;

namespace BoilerplateJWT.Tests.DomainLayer
{
    public class ClaimsPrincipalExtensionsTests
    {
        private static ClaimsPrincipal WithNameId(string? value)
        {
            ClaimsIdentity identity = value is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, value) });
            return new ClaimsPrincipal(identity);
        }

        [Fact]
        public void GetUserIdOrNull_ValidInt_ReturnsId() =>
            Assert.Equal(42, WithNameId("42").GetUserIdOrNull());

        [Fact]
        public void GetUserIdOrNull_NoClaim_ReturnsNull() =>
            Assert.Null(WithNameId(null).GetUserIdOrNull());

        [Theory]
        [InlineData("not-a-number")]
        [InlineData("")]
        [InlineData("3.14")]
        public void GetUserIdOrNull_NonNumeric_ReturnsNull(string value) =>
            Assert.Null(WithNameId(value).GetUserIdOrNull());

        [Fact]
        public void GetUserId_ValidInt_ReturnsId() =>
            Assert.Equal(7, WithNameId("7").GetUserId());

        [Fact]
        public void GetUserId_NoClaim_Throws() =>
            Assert.Throws<UnauthorizedAccessException>(() => WithNameId(null).GetUserId());

        [Fact]
        public void GetUserId_NonNumeric_Throws() =>
            Assert.Throws<UnauthorizedAccessException>(() => WithNameId("abc").GetUserId());

        [Fact]
        public void GetUserId_NegativeAndZero_AreParsed()
        {
            Assert.Equal(0, WithNameId("0").GetUserId());
            Assert.Equal(-5, WithNameId("-5").GetUserId());
        }
    }
}
