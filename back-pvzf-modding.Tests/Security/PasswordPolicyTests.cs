using System.Text;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using Xunit;

namespace BoilerplateJWT.Tests.Security
{
    public class PasswordPolicyTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Validate_NullOrEmpty_Fails(string? pwd)
        {
            PasswordPolicyResult r = PasswordPolicy.Validate(pwd);
            Assert.False(r.IsValid);
            Assert.NotNull(r.Error);
        }

        [Theory]
        [InlineData("Ab1!aaa")]      // 7
        [InlineData("Ab1!aaaaaa")]   // 11, juste sous 12
        public void Validate_TooShort_Fails(string pwd)
        {
            PasswordPolicyResult r = PasswordPolicy.Validate(pwd);
            Assert.False(r.IsValid);
            Assert.Contains("12", r.Error);
        }

        [Fact]
        public void Validate_ExactlyMinLength_WithAllClasses_Ok()
        {
            // 12 chars : maj, min, chiffre, special
            PasswordPolicyResult r = PasswordPolicy.Validate("Abcdefg1!xyz");
            Assert.True(r.IsValid);
            Assert.Null(r.Error);
        }

        [Fact]
        public void Validate_Over72Bytes_Fails()
        {
            // 73 caractères ASCII = 73 octets > 72
            string pwd = "Aa1!" + new string('x', 69);
            Assert.Equal(73, Encoding.UTF8.GetByteCount(pwd));

            PasswordPolicyResult r = PasswordPolicy.Validate(pwd);
            Assert.False(r.IsValid);
            Assert.Contains("72", r.Error);
        }

        [Fact]
        public void Validate_MultiByteChars_CountedInBytesNotChars()
        {
            // 'é' = 2 octets UTF-8. 40 'é' = 80 octets > 72, mais seulement 44 chars.
            string pwd = "Aa1!" + new string('é', 40);
            Assert.True(pwd.Length <= 72);
            Assert.True(Encoding.UTF8.GetByteCount(pwd) > 72);

            PasswordPolicyResult r = PasswordPolicy.Validate(pwd);
            Assert.False(r.IsValid);
            Assert.Contains("72", r.Error);
        }

        [Theory]
        [InlineData("abcdefg1!xyz")]   // pas de majuscule
        [InlineData("ABCDEFG1!XYZ")]   // pas de minuscule
        [InlineData("Abcdefghi!xyz")]  // pas de chiffre
        [InlineData("Abcdefghi1xyz")]  // pas de special
        public void Validate_MissingCharClass_Fails(string pwd)
        {
            PasswordPolicyResult r = PasswordPolicy.Validate(pwd);
            Assert.False(r.IsValid);
            Assert.Contains("majuscule", r.Error);
        }

        [Theory]
        [InlineData("Abcdefg1!xyz")]
        [InlineData("P@ssw0rd1234")]
        [InlineData("Tr0ub4dour&3!!")]
        [InlineData("Aa1!Aa1!Aa1!")]
        public void Validate_StrongPasswords_Ok(string pwd) =>
            Assert.True(PasswordPolicy.Validate(pwd).IsValid);

        [Fact]
        public void Validate_SpaceCountsAsSpecial()
        {
            // espace n'est ni upper/lower/digit -> branche "special"
            PasswordPolicyResult r = PasswordPolicy.Validate("Abcdefg1 xyzz");
            Assert.True(r.IsValid);
        }

        [Fact]
        public void Result_OkAndFail_Factories()
        {
            Assert.True(PasswordPolicyResult.Ok().IsValid);
            Assert.Null(PasswordPolicyResult.Ok().Error);

            PasswordPolicyResult fail = PasswordPolicyResult.Fail("boom");
            Assert.False(fail.IsValid);
            Assert.Equal("boom", fail.Error);
        }
    }
}
