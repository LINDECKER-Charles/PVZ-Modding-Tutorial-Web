namespace BoilerplateJWT.Domain.Authorization
{
    /// <summary>
    /// Définition d'un scope MCP : domaine × action, nature (lecture/écriture) et rôle minimal du
    /// site qui détient déjà ce droit. Un scope ne fait JAMAIS que refléter un droit existant.
    /// </summary>
    public sealed record McpScopeDefinition(string Name, string Domain, string Action, bool IsWrite, string MinRole);

    /// <summary>
    /// Catalogue des scopes du serveur MCP, source unique pour l'émission des jetons, le filtrage
    /// de <c>tools/list</c>, la revérification de chaque <c>tools/call</c>, l'UI d'administration
    /// et la documentation (docs/MCP.md).
    /// <para>
    /// Plafonnement : un scope accordé n'est EFFECTIF que si le propriétaire détient, au moment de la
    /// requête, le rôle minimal du scope ; le jeton entier est inopérant si le propriétaire n'est plus
    /// administrateur (<see cref="OwnerCanUseMcp"/>). Lecture seule ⇒ aucun scope d'écriture effectif.
    /// </para>
    /// </summary>
    public static class McpScopes
    {
        public const string TutorialRead = "tutorial:read";
        public const string TutorialWrite = "tutorial:write";
        public const string TutorialPublish = "tutorial:publish";
        public const string MediaWrite = "media:write";
        public const string ForumRead = "forum:read";
        public const string ForumWrite = "forum:write";
        public const string ForumPublish = "forum:publish";
        public const string ModerationRead = "moderation:read";
        public const string ModerationWrite = "moderation:write";
        public const string UsersRead = "users:read";
        public const string UsersModerate = "users:moderate";
        public const string AnalyticsRead = "analytics:read";
        public const string AuditRead = "audit:read";

        /// <summary>
        /// Pseudo-scope des outils d'introspection du jeton lui-même (identité, droits effectifs) :
        /// implicitement accordé à tout appelant authentifié, jamais attribuable.
        /// </summary>
        public const string Identity = "identity";

        /// <summary>Ordre = ordre d'affichage (groupé par domaine).</summary>
        public static readonly IReadOnlyList<McpScopeDefinition> All = new[]
        {
            new McpScopeDefinition(TutorialRead, "tutorial", "read", false, Roles.Moddeur),
            new McpScopeDefinition(TutorialWrite, "tutorial", "write", true, Roles.Moddeur),
            new McpScopeDefinition(TutorialPublish, "tutorial", "publish", true, Roles.Moddeur),
            new McpScopeDefinition(MediaWrite, "media", "write", true, Roles.Moddeur),
            new McpScopeDefinition(ForumRead, "forum", "read", false, Roles.User),
            new McpScopeDefinition(ForumWrite, "forum", "write", true, Roles.User),
            new McpScopeDefinition(ForumPublish, "forum", "publish", true, Roles.User),
            new McpScopeDefinition(ModerationRead, "moderation", "read", false, Roles.Moderateur),
            new McpScopeDefinition(ModerationWrite, "moderation", "write", true, Roles.Moderateur),
            new McpScopeDefinition(UsersRead, "users", "read", false, Roles.Admin),
            new McpScopeDefinition(UsersModerate, "users", "moderate", true, Roles.Moderateur),
            new McpScopeDefinition(AnalyticsRead, "analytics", "read", false, Roles.Admin),
            new McpScopeDefinition(AuditRead, "audit", "read", false, Roles.Admin),
        };

        private static readonly Dictionary<string, McpScopeDefinition> ByName =
            All.ToDictionary(s => s.Name, StringComparer.Ordinal);

        /// <summary>Préréglages proposés à la création d'un jeton (l'admin peut ensuite affiner).</summary>
        public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Presets =
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["read_only"] = All.Where(s => !s.IsWrite).Select(s => s.Name).ToArray(),
                ["editor"] = new[] { TutorialRead, TutorialWrite, MediaWrite, ForumRead, ForumWrite },
                ["full"] = All.Select(s => s.Name).ToArray(),
            };

        public static bool TryGet(string? name, out McpScopeDefinition definition)
        {
            if (name != null && ByName.TryGetValue(name, out McpScopeDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = null!;
            return false;
        }

        /// <summary>Le serveur MCP est réservé aux administrateurs (ADMIN, SUPER_ADMIN) au moment de la requête.</summary>
        public static bool OwnerCanUseMcp(string? ownerRole) =>
            Roles.Rank(ownerRole) >= Roles.Rank(Roles.Admin);

        /// <summary>
        /// Scopes effectivement utilisables : accordés ∩ connus ∩ couverts par le rôle courant du
        /// propriétaire, privés des scopes d'écriture en lecture seule. Vide si le propriétaire
        /// n'a plus accès au MCP.
        /// </summary>
        public static IReadOnlySet<string> Effective(IEnumerable<string> granted, string? ownerRole, bool readOnly)
        {
            HashSet<string> effective = new(StringComparer.Ordinal);
            if (!OwnerCanUseMcp(ownerRole))
                return effective;

            int rank = Roles.Rank(ownerRole);
            foreach (string name in granted)
            {
                if (!TryGet(name, out McpScopeDefinition def)) continue;
                if (rank < Roles.Rank(def.MinRole)) continue;
                if (readOnly && def.IsWrite) continue;
                effective.Add(def.Name);
            }

            return effective;
        }

        /// <summary>Sérialisation canonique (ordre du catalogue, dédoublonnée, séparateur espace).</summary>
        public static string Serialize(IEnumerable<string> scopes)
        {
            HashSet<string> set = new(scopes, StringComparer.Ordinal);
            return string.Join(' ', All.Where(s => set.Contains(s.Name)).Select(s => s.Name));
        }

        public static IReadOnlyList<string> Parse(string? serialized) =>
            string.IsNullOrWhiteSpace(serialized)
                ? Array.Empty<string>()
                : serialized.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
