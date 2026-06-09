using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    public class RefreshService : IRefreshService
    {
        private readonly AppDbContext _context;

        public RefreshService(AppDbContext context)
        {
            _context = context;
        }

        private async Task<string> CreateRefreshTokenAsync(User user)
        {
            // 256 bits via RandomNumberGenerator (cf. HexaToken).
            // Le plain token part côté client (cookie), seul le SHA-256 est stocké en base.
            string plain = HexaToken.GenerateHexToken(64);

            RefreshToken token = new RefreshToken
            {
                Token = TokenHasher.Hash(plain),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                UserId = user.Id
            };
            _context.RefreshTokens.Add(token);
            await _context.SaveChangesAsync();
            return plain;
        }

        public async Task<string> RefreshTokenAsync(User user)
        {
            if (user.RefreshToken != null)
            {
                _context.RefreshTokens.Remove(user.RefreshToken);
                await _context.SaveChangesAsync();
            }
            string newRefreshToken = await CreateRefreshTokenAsync(user);

            return newRefreshToken;
        }

        public async Task InvalidateRefreshTokenAsync(User user)
        {
            if (user.RefreshToken != null)
            {
                _context.RefreshTokens.Remove(user.RefreshToken);
                await _context.SaveChangesAsync();
            }
        }

        public async Task RevokeAllForUserAsync(int userId)
        {
            // Suppression en masse de tous les RT du user (un compte peut en cumuler
            // plusieurs malgré la nav 1-1 sur User). ExecuteDelete : un seul DELETE ciblé.
            await _context.RefreshTokens
                .Where(rt => rt.UserId == userId)
                .ExecuteDeleteAsync();
        }
    }
}
