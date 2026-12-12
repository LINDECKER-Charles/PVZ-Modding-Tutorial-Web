namespace BoilerplateJWT.API_Layer.Dtos.Mcp
{
    // --- Entrées ---

    /// <summary>
    /// Création d'un jeton MCP. <c>ExpiresInDays</c> est obligatoire (1..Mcp:MaxTokenLifetimeDays) ;
    /// <c>AllowedIps</c> restreint optionnellement les adresses sources (IP ou CIDR).
    /// </summary>
    public record CreateMcpTokenRequest(
        string Name,
        IReadOnlyList<string> Scopes,
        int ExpiresInDays,
        bool ReadOnly = false,
        IReadOnlyList<string>? AllowedIps = null);

    // --- Sorties ---

    /// <summary>
    /// État d'un jeton. <c>Suspended</c> : le propriétaire n'est plus administrateur (rétrogradé ou
    /// gelé), le jeton est inopérant tant que ses droits ne sont pas rétablis.
    /// </summary>
    public enum McpTokenStatus { Active, Expired, Revoked, Suspended }

    public record McpTokenOwner(int Id, string Slug, string? Username);

    public record McpTokenItem(
        int Id,
        string Name,
        string DisplayPrefix,
        IReadOnlyList<string> Scopes,
        IReadOnlyList<string> EffectiveScopes,
        bool ReadOnly,
        IReadOnlyList<string> AllowedIps,
        DateTime CreatedAt,
        DateTime ExpiresAt,
        DateTime? RevokedAt,
        DateTime? LastUsedAt,
        string? LastUsedIp,
        long UseCount,
        McpTokenStatus Status,
        McpTokenOwner Owner);

    /// <summary>Résultat de création : le secret n'est renvoyé qu'ici, une seule fois.</summary>
    public record McpTokenCreated(McpTokenItem Token, string Secret);

    public record McpScopeDto(string Name, string Domain, string Action, bool IsWrite, string MinRole, bool Grantable);

    public record McpToolDto(string Name, string Scope, bool ReadOnly);

    /// <summary>Configuration exposée à l'admin pour construire l'écran « Connexions IA (MCP) ».</summary>
    public record McpConfigDto(
        bool Enabled,
        string EndpointPath,
        int MaxTokenLifetimeDays,
        int DefaultTokenLifetimeDays,
        int MaxActiveTokensPerOwner,
        IReadOnlyList<McpScopeDto> Scopes,
        IReadOnlyDictionary<string, IReadOnlyList<string>> Presets,
        IReadOnlyList<McpToolDto> Tools);

    /// <summary>Entrée du journal d'utilisation d'un jeton (extraite du journal d'audit).</summary>
    public record McpUsageEntry(DateTime Ts, string Action, string? Message, string? Ip);

    public record McpUsagePage(IReadOnlyList<McpUsageEntry> Entries, bool HasMore);
}
