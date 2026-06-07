using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Security.Token;

namespace BoilerplateJWT.Domain.Factories
{
    public class VerifyTokenFactory
    {
        /// <summary>
        /// Génère un verification-token aléatoire (128 bits) : le plain token est à
        /// envoyer par email, seul le SHA-256 est persisté.
        /// </summary>
        public static (string PlainToken, VerificationToken Entity) CreateVerifyToken(User user)
        {
            string plain = HexaToken.GenerateHexToken(32);
            VerificationToken entity = new VerificationToken
            {
                Token = TokenHasher.Hash(plain),
                UserId = user.Id,
                User = user
            };
            return (plain, entity);
        }
    }
}
