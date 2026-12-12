using BoilerplateJWT.Infrastructure.Data;
using Xunit;

namespace BoilerplateJWT.Tests.Data
{
    public sealed class LikePatternTests
    {
        [Theory]
        [InlineData("plant", "%plant%")]
        [InlineData("  zombie  ", "%zombie%")]
        [InlineData("_", @"%\_%")]
        [InlineData("100%", @"%100\%%")]
        [InlineData(@"C:\mods\", @"%C:\\mods\\%")]
        [InlineData(@"a\%_b", @"%a\\\%\_b%")]
        public void Contains_EscapesWildcardsAndEscapeCharacter(string term, string expected)
        {
            Assert.Equal(expected, LikePattern.Contains(term));
        }

        [Fact]
        public void Contains_BoundsTheTermLength()
        {
            string pattern = LikePattern.Contains(new string('a', 5000));

            Assert.Equal(LikePattern.MaxTermLength + 2, pattern.Length);
        }
    }
}
