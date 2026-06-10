using BoilerplateJWT.Infrastructure.Services.Security.Email;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    public class EmailNormalizerTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\t\n")]
        public void Normalize_NullOrWhitespace_ReturnsNull(string? email) =>
            Assert.Null(EmailNormalizer.Normalize(email));

        [Theory]
        [InlineData("Jean@X.com", "jean@x.com")]
        [InlineData("  JEAN@X.COM  ", "jean@x.com")]
        [InlineData("user@DOMAIN.io", "user@domain.io")]
        public void Normalize_TrimsAndLowercases(string input, string expected) =>
            Assert.Equal(expected, EmailNormalizer.Normalize(input));

        [Theory]
        [InlineData("a@b.com")]
        [InlineData("  First.Last@Example.COM ")]
        public void IsValid_WellFormed_True(string email) =>
            Assert.True(EmailNormalizer.IsValid(email));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not-an-email")]
        [InlineData("@nodomain")]
        [InlineData("nolocal@")]
        public void IsValid_Malformed_False(string? email) =>
            Assert.False(EmailNormalizer.IsValid(email));
    }
}
