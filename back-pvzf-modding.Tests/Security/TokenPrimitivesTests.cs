using System.Text.RegularExpressions;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    public class HexaTokenTests
    {
        [Theory]
        [InlineData(2)]
        [InlineData(32)]
        [InlineData(64)]
        [InlineData(128)]
        public void GenerateHexToken_EvenLength_ReturnsExactLengthUppercaseHex(int len)
        {
            string token = HexaToken.GenerateHexToken(len);

            Assert.Equal(len, token.Length);
            Assert.Matches(new Regex("^[0-9A-F]+$"), token);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(63)]
        public void GenerateHexToken_OddLength_Throws(int len) =>
            Assert.Throws<ArgumentException>(() => HexaToken.GenerateHexToken(len));

        [Fact]
        public void GenerateHexToken_ZeroLength_ReturnsEmpty() =>
            Assert.Equal(string.Empty, HexaToken.GenerateHexToken(0));

        [Fact]
        public void GenerateHexToken_IsRandom_NoCollisionAcrossCalls()
        {
            HashSet<string> seen = new();
            for (int i = 0; i < 100; i++)
                Assert.True(seen.Add(HexaToken.GenerateHexToken(32)));
        }
    }

    public class TokenHasherTests
    {
        [Fact]
        public void Hash_IsDeterministic_SameInputSameOutput() =>
            Assert.Equal(TokenHasher.Hash("hello"), TokenHasher.Hash("hello"));

        [Fact]
        public void Hash_DifferentInput_DifferentOutput() =>
            Assert.NotEqual(TokenHasher.Hash("a"), TokenHasher.Hash("b"));

        [Fact]
        public void Hash_ReturnsSha256HexUppercase_64Chars()
        {
            string h = TokenHasher.Hash("anything");
            Assert.Equal(64, h.Length);
            Assert.Matches(new Regex("^[0-9A-F]+$"), h);
        }

        [Fact]
        public void Hash_KnownVector_MatchesSha256OfEmpty()
        {
            // SHA-256("") = e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855
            Assert.Equal(
                "E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855",
                TokenHasher.Hash(string.Empty));
        }

        [Fact]
        public void FixedTimeEquals_SameHash_True()
        {
            string h = TokenHasher.Hash("token");
            Assert.True(TokenHasher.FixedTimeEquals(h, h));
        }

        [Fact]
        public void FixedTimeEquals_DifferentSameLength_False()
        {
            string a = TokenHasher.Hash("a");
            string b = TokenHasher.Hash("b");
            Assert.False(TokenHasher.FixedTimeEquals(a, b));
        }

        [Fact]
        public void FixedTimeEquals_DifferentLength_FalseFast() =>
            Assert.False(TokenHasher.FixedTimeEquals("ABC", "ABCD"));
    }
}
