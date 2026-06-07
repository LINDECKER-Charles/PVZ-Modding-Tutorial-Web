using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Security.Token;

namespace BoilerplateJWT.Domain.Factories
{
    public class ResetTokenFactory
    {
        /// <summary>
        /// Génère un reset-token aléatoire (256 bits) : le plain token est à envoyer
        /// par email, seul le SHA-256 est persisté.
        /// </summary>
        public static (string PlainToken, ResetToken Entity) CreateResetToken(User user)
        {
            string plain = HexaToken.GenerateHexToken(64);
            ResetToken entity = new ResetToken
            {
                Token = TokenHasher.Hash(plain),
                UserId = user.Id,
                User = user
            };
            return (plain, entity);
        }
    }
}
