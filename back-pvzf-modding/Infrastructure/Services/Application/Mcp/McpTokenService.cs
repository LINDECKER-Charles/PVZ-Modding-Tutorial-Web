using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Mcp;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Mcp;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.Infrastructure.Services.Application.Mcp
{
    public sealed class McpTokenService : IMcpTokenService
    {
        /// <summary>Préfixe identifiable des secrets (détection de fuite, scanners de secrets).</summary>
        public const string SecretPrefix = "pvzfmcp_";

        private const int SecretBytes = 32;
        private const int DisplayChars = 8;
        private const int NameMaxLength = 100;
        private const int ListCap = 200;
        private const int UsageMaxLimit = 200;

        /// <summary>Longueur exacte d'un secret : préfixe + base64url de 32 octets (43 caractères).</summary>
        public static readonly int SecretLength = SecretPrefix.Length + Base64Url.GetEncodedLength(SecretBytes);

        private readonly AppDbContext _context;
        private readonly IAuditLogger _auditLogger;
        private readonly IAuditLogReader _auditLogReader;
        private readonly IOptionsMonitor<McpOptions> _options;
        private readonly TimeProvider _clock;

        public McpTokenService(
            AppDbContext context,
            IAuditLogger auditLogger,
            IAuditLogReader auditLogReader,
            IOptionsMonitor<McpOptions> options,
            TimeProvider clock)
        {
            _context = context;
            _auditLogger = auditLogger;
            _auditLogReader = auditLogReader;
            _options = options;
            _clock = clock;
        }

        public async Task<ServiceResult<McpTokenCreated>> CreateAsync(
            int actorId, string? actorRole, CreateMcpTokenRequest request, CancellationToken ct = default)
        {
            if (!McpScopes.OwnerCanUseMcp(actorRole))
                return ServiceResult<McpTokenCreated>.Fail("Réservé aux administrateurs.");

            McpOptions options = _options.CurrentValue;

            string name = (request.Name ?? string.Empty).Trim();
            if (name.Length is 0 or > NameMaxLength)
                return ServiceResult<McpTokenCreated>.Fail($"Le nom doit contenir entre 1 et {NameMaxLength} caractères.");

            int maxDays = Math.Max(1, options.MaxTokenLifetimeDays);
            if (request.ExpiresInDays < 1 || request.ExpiresInDays > maxDays)
                return ServiceResult<McpTokenCreated>.Fail($"L'expiration doit être comprise entre 1 et {maxDays} jours.");

            IReadOnlyList<string> requested = request.Scopes ?? Array.Empty<string>();
            if (requested.Count == 0)
                return ServiceResult<McpTokenCreated>.Fail("Au moins un scope est requis.");

            int actorRank = Roles.Rank(actorRole);
            foreach (string scope in requested)
            {
                if (!McpScopes.TryGet(scope, out McpScopeDefinition def))
                    return ServiceResult<McpTokenCreated>.Fail($"Scope inconnu : {Truncate(scope, 40)}.");
                if (actorRank < Roles.Rank(def.MinRole))
                    return ServiceResult<McpTokenCreated>.Fail($"Votre rôle ne couvre pas le scope {def.Name}.");
                if (request.ReadOnly && def.IsWrite)
                    return ServiceResult<McpTokenCreated>.Fail($"Le scope {def.Name} est incompatible avec un jeton en lecture seule.");
            }

            List<string> allowedIps = new();
            foreach (string raw in request.AllowedIps ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string? normalized = McpIpAllowList.Normalize(raw);
                if (normalized == null)
                    return ServiceResult<McpTokenCreated>.Fail($"Adresse IP ou plage CIDR invalide : {Truncate(raw, 60)}.");
                if (!allowedIps.Contains(normalized))
                    allowedIps.Add(normalized);
            }
            if (allowedIps.Count > McpIpAllowList.MaxEntries)
                return ServiceResult<McpTokenCreated>.Fail($"Au plus {McpIpAllowList.MaxEntries} restrictions d'IP.");

            DateTime now = _clock.GetUtcNow().UtcDateTime;
            int active = await _context.McpAccessTokens.CountAsync(
                t => t.OwnerId == actorId && t.RevokedAt == null && t.ExpiresAt > now, ct);
            if (active >= options.MaxActiveTokensPerOwner)
                return ServiceResult<McpTokenCreated>.Fail(
                    $"Limite de {options.MaxActiveTokensPerOwner} jetons actifs atteinte : révoquez-en un d'abord.");

            string secret = GenerateSecret();
            McpAccessToken token = new()
            {
                OwnerId = actorId,
                Name = name,
                DisplayPrefix = secret[..(SecretPrefix.Length + DisplayChars)],
                TokenHash = TokenHasher.Hash(secret),
                Scopes = McpScopes.Serialize(requested),
                ReadOnly = request.ReadOnly,
                AllowedIps = allowedIps.Count == 0 ? null : string.Join(',', allowedIps),
                CreatedAt = now,
                ExpiresAt = now.AddDays(request.ExpiresInDays),
            };

            _context.McpAccessTokens.Add(token);
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync(McpAudit.TokenCreated, actorId,
                $"{McpAudit.TokenTag(token.Id)}prefix={token.DisplayPrefix} scopes=[{token.Scopes}] " +
                $"readOnly={token.ReadOnly} expiresAt={token.ExpiresAt:O} ipRestricted={allowedIps.Count > 0}");

            McpTokenItem item = (await ProjectAsync(_context.McpAccessTokens.Where(t => t.Id == token.Id), ct)).Single();
            return ServiceResult<McpTokenCreated>.Ok("Jeton créé.", new McpTokenCreated(item, secret));
        }

        public async Task<IReadOnlyList<McpTokenItem>> ListAsync(
            int actorId, string? actorRole, bool allOwners, CancellationToken ct = default)
        {
            IQueryable<McpAccessToken> query = _context.McpAccessTokens.AsNoTracking();
            if (!(allOwners && actorRole == Roles.SuperAdmin))
                query = query.Where(t => t.OwnerId == actorId);

            return await ProjectAsync(query.OrderByDescending(t => t.CreatedAt).Take(ListCap), ct);
        }

        public async Task<ServiceResult> RevokeAsync(int actorId, string? actorRole, int tokenId, CancellationToken ct = default)
        {
            McpAccessToken? token = await _context.McpAccessTokens.FirstOrDefaultAsync(t => t.Id == tokenId, ct);
            if (token == null || !CanManage(token.OwnerId, actorId, actorRole))
                return ServiceResult.Fail("Jeton introuvable.");

            if (token.RevokedAt != null)
                return ServiceResult.Ok("Jeton déjà révoqué.");

            token.RevokedAt = _clock.GetUtcNow().UtcDateTime;
            token.RevokedById = actorId;
            await _context.SaveChangesAsync(ct);

            await _auditLogger.LogAsync(McpAudit.TokenRevoked, actorId,
                $"{McpAudit.TokenTag(token.Id)}prefix={token.DisplayPrefix} owner={token.OwnerId}");

            return ServiceResult.Ok("Jeton révoqué.");
        }

        public async Task<ServiceResult<McpUsagePage>> GetUsageAsync(
            int actorId, string? actorRole, int tokenId, int limit, int offset, CancellationToken ct = default)
        {
            int? ownerId = await _context.McpAccessTokens
                .Where(t => t.Id == tokenId)
                .Select(t => (int?)t.OwnerId)
                .FirstOrDefaultAsync(ct);
            if (ownerId == null || !CanManage(ownerId.Value, actorId, actorRole))
                return ServiceResult<McpUsagePage>.Fail("Jeton introuvable.");

            AuditLogPage page = await _auditLogReader.QueryAsync(new AuditLogQuery
            {
                MessagePrefix = McpAudit.TokenTag(tokenId),
                Limit = Math.Clamp(limit, 1, UsageMaxLimit),
                Offset = Math.Max(0, offset),
            }, ct);

            List<McpUsageEntry> entries = page.Entries
                .Where(e => e.Action.StartsWith("MCP_", StringComparison.Ordinal))
                .Select(e => new McpUsageEntry(e.Ts, e.Action, e.Message, e.Ip))
                .ToList();

            return ServiceResult<McpUsagePage>.Ok("OK", new McpUsagePage(entries, page.HasMore));
        }

        public async Task<McpAuthenticationResult> AuthenticateAsync(
            string? rawToken, IPAddress? remoteIp, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(rawToken))
                return McpAuthenticationResult.Fail(McpAuthFailure.Missing);

            // Forme vérifiée avant tout accès base : un JWT de session ou une valeur arbitraire
            // n'atteint jamais la recherche par empreinte.
            if (rawToken.Length != SecretLength || !rawToken.StartsWith(SecretPrefix, StringComparison.Ordinal))
                return McpAuthenticationResult.Fail(McpAuthFailure.Malformed);

            string hash = TokenHasher.Hash(rawToken);
            var row = await _context.McpAccessTokens
                .AsNoTracking()
                .Where(t => t.TokenHash == hash)
                .Select(t => new
                {
                    Token = t,
                    OwnerRole = t.Owner.Role,
                    OwnerLanguage = t.Owner.PreferredLanguage,
                })
                .FirstOrDefaultAsync(ct);

            // Comparaison en temps constant de l'empreinte retrouvée (défense en profondeur).
            if (row == null || !TokenHasher.FixedTimeEquals(row.Token.TokenHash, hash))
                return McpAuthenticationResult.Fail(McpAuthFailure.Unknown);

            McpAccessToken token = row.Token;
            DateTime now = _clock.GetUtcNow().UtcDateTime;

            if (token.RevokedAt != null)
                return McpAuthenticationResult.Fail(McpAuthFailure.Revoked, token.Id);
            if (token.ExpiresAt <= now)
                return McpAuthenticationResult.Fail(McpAuthFailure.Expired, token.Id);
            if (!McpScopes.OwnerCanUseMcp(row.OwnerRole))
                return McpAuthenticationResult.Fail(McpAuthFailure.OwnerNotAllowed, token.Id);
            if (!McpIpAllowList.Allows(token.AllowedIps, remoteIp))
                return McpAuthenticationResult.Fail(McpAuthFailure.IpNotAllowed, token.Id);

            await RecordUsageAsync(token.Id, now, remoteIp, ct);

            IReadOnlySet<string> scopes = McpScopes.Effective(McpScopes.Parse(token.Scopes), row.OwnerRole, token.ReadOnly);
            return McpAuthenticationResult.Ok(new McpCaller(
                token.Id, token.Name, token.OwnerId, row.OwnerRole, row.OwnerLanguage,
                scopes, token.ReadOnly, token.ExpiresAt));
        }

        // --- Helpers ---

        private static bool CanManage(int ownerId, int actorId, string? actorRole) =>
            ownerId == actorId || actorRole == Roles.SuperAdmin;

        private static string GenerateSecret() =>
            SecretPrefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretBytes));

        /// <summary>
        /// Dernière utilisation + compteur. En relationnel : une seule instruction UPDATE atomique
        /// (pas de perte d'incrément sous concurrence) ; sinon (tests InMemory) mise à jour suivie.
        /// </summary>
        private async Task RecordUsageAsync(int tokenId, DateTime now, IPAddress? remoteIp, CancellationToken ct)
        {
            string? ip = Truncate(remoteIp?.ToString(), 45);

            if (_context.Database.IsRelational())
            {
                await _context.McpAccessTokens
                    .Where(t => t.Id == tokenId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(t => t.LastUsedAt, now)
                        .SetProperty(t => t.LastUsedIp, ip)
                        .SetProperty(t => t.UseCount, t => t.UseCount + 1), ct);
                return;
            }

            McpAccessToken? tracked = await _context.McpAccessTokens.FirstOrDefaultAsync(t => t.Id == tokenId, ct);
            if (tracked == null) return;
            tracked.LastUsedAt = now;
            tracked.LastUsedIp = ip;
            tracked.UseCount++;
            await _context.SaveChangesAsync(ct);
        }

        private async Task<IReadOnlyList<McpTokenItem>> ProjectAsync(IQueryable<McpAccessToken> query, CancellationToken ct)
        {
            var rows = await query
                .Select(t => new
                {
                    Token = t,
                    OwnerSlug = t.Owner.Slug,
                    OwnerUsername = t.Owner.Username,
                    OwnerRole = t.Owner.Role,
                })
                .ToListAsync(ct);

            DateTime now = _clock.GetUtcNow().UtcDateTime;
            return rows.Select(r =>
            {
                McpAccessToken t = r.Token;
                IReadOnlyList<string> granted = McpScopes.Parse(t.Scopes);
                McpTokenStatus status =
                    t.RevokedAt != null ? McpTokenStatus.Revoked
                    : t.ExpiresAt <= now ? McpTokenStatus.Expired
                    : !McpScopes.OwnerCanUseMcp(r.OwnerRole) ? McpTokenStatus.Suspended
                    : McpTokenStatus.Active;

                return new McpTokenItem(
                    t.Id, t.Name, t.DisplayPrefix, granted,
                    McpScopes.Parse(McpScopes.Serialize(McpScopes.Effective(granted, r.OwnerRole, t.ReadOnly))),
                    t.ReadOnly, McpIpAllowList.Parse(t.AllowedIps),
                    t.CreatedAt, t.ExpiresAt, t.RevokedAt, t.LastUsedAt, t.LastUsedIp, t.UseCount,
                    status, new McpTokenOwner(t.OwnerId, r.OwnerSlug, r.OwnerUsername));
            }).ToList();
        }

        private static string? Truncate(string? value, int max) =>
            value == null || value.Length <= max ? value : value[..max];
    }
}
