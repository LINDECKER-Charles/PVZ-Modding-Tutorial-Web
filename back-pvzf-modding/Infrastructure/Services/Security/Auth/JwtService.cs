using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BoilerplateJWT.Domain.Entities.Users;
using Microsoft.IdentityModel.Tokens;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    public class JwtService
    {
        private readonly SymmetricSecurityKey _signingKey;
        private readonly string _issuer;
        private readonly string _audience;

        public JwtService(string key, string issuer, string audience)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("JWT signing key is required", nameof(key));
            if (string.IsNullOrWhiteSpace(issuer))
                throw new ArgumentException("JWT issuer is required", nameof(issuer));
            if (string.IsNullOrWhiteSpace(audience))
                throw new ArgumentException("JWT audience is required", nameof(audience));

            _signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
            _issuer = issuer;
            _audience = audience;
        }

        public const string SlugClaim = "slug";
        public const string LangClaim = "lang";

        public string GenerateToken(User user)
        {
            var tokenHandler = new JwtSecurityTokenHandler();

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Email, user.Email),
                    new Claim(ClaimTypes.Role, user.Role),
                    new Claim(SlugClaim, user.Slug),
                    new Claim(LangClaim, user.PreferredLanguage)
                }),
                Issuer = _issuer,
                Audience = _audience,
                Expires = DateTime.UtcNow.AddMinutes(5),
                SigningCredentials = new SigningCredentials(
                    _signingKey,
                    SecurityAlgorithms.HmacSha256Signature)
            };

            SecurityToken token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }
    }
}
