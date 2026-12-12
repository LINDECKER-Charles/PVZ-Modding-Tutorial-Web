using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Mcp;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    /// <summary>
    /// Point unique de révocation des accès d'un compte. À appeler dès que ses identifiants ou ses
    /// droits changent (réinitialisation ou changement de mot de passe, changement d'e-mail,
    /// rétrogradation, gel, bannissement) : les sessions (refresh tokens) et les jetons MCP sont
    /// révoqués, l'état de compte en cache est évincé.
    /// </summary>
    public interface IAccountSessionRevoker
    {
        Task RevokeAllAsync(int userId, int? actorId, string reason, CancellationToken ct = default);

        /// <summary>Rôle ou statut modifié sans révocation (dégel, promotion) : relecture immédiate.</summary>
        void RefreshAccountState(int userId);
    }

    public sealed class AccountSessionRevoker : IAccountSessionRevoker
    {
        public const string AuditAction = "USER_SESSIONS_REVOKED";

        private readonly AppDbContext _context;
        private readonly IAccountStateCache _accounts;
        private readonly IAuditLogger _auditLogger;
        private readonly TimeProvider _clock;

        public AccountSessionRevoker(
            AppDbContext context, IAccountStateCache accounts, IAuditLogger auditLogger, TimeProvider clock)
        {
            _context = context;
            _accounts = accounts;
            _auditLogger = auditLogger;
            _clock = clock;
        }

        public async Task RevokeAllAsync(int userId, int? actorId, string reason, CancellationToken ct = default)
        {
            // Chargement + suppression (et non ExecuteDelete) : même chemin en base et sous InMemory.
            List<RefreshToken> sessions = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId)
                .ToListAsync(ct);
            _context.RefreshTokens.RemoveRange(sessions);

            DateTime now = _clock.GetUtcNow().UtcDateTime;
            List<McpAccessToken> mcpTokens = await _context.McpAccessTokens
                .Where(t => t.OwnerId == userId && t.RevokedAt == null)
                .ToListAsync(ct);
            foreach (McpAccessToken token in mcpTokens)
            {
                token.RevokedAt = now;
                token.RevokedById = actorId;
            }

            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Une session a été supprimée entre-temps (logout, rotation) : l'état cible
                // « aucune session » est atteint. Les jetons MCP sont rejoués seuls.
                foreach (RefreshToken session in sessions)
                    _context.Entry(session).State = EntityState.Detached;
                await _context.SaveChangesAsync(ct);
            }

            _accounts.Evict(userId);

            await _auditLogger.LogAsync(AuditAction, actorId,
                $"User #{userId} : {sessions.Count} session(s) et {mcpTokens.Count} jeton(s) MCP révoqués ({reason}).");
        }

        public void RefreshAccountState(int userId) => _accounts.Evict(userId);
    }
}
