using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp
{
    /// <summary>
    /// Scope exigé par un outil MCP. Obligatoire : un outil sans cet attribut est absent du catalogue,
    /// donc masqué de <c>tools/list</c> et refusé à l'appel (fail-closed).
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class McpScopeAttribute(string scope) : Attribute
    {
        public string Scope { get; } = scope;
    }

    public sealed record McpToolEntry(string Name, string Scope, bool IsWrite);

    /// <summary>
    /// Catalogue outil → scope, construit une fois depuis les outils réellement enregistrés auprès du
    /// SDK (attributs de la méthode exposés par <see cref="McpServerTool.Metadata"/>). Source unique du
    /// filtrage de <c>tools/list</c>, de la revérification de <c>tools/call</c>, de la matrice exposée à
    /// l'admin et de la documentation. Un outil sans <see cref="McpScopeAttribute"/> n'y figure pas :
    /// il est donc masqué et refusé (fail-closed).
    /// </summary>
    public sealed class McpToolCatalog
    {
        private readonly Dictionary<string, McpToolEntry> _byName;

        public McpToolCatalog(IEnumerable<McpServerTool> tools)
        {
            _byName = new Dictionary<string, McpToolEntry>(StringComparer.Ordinal);
            foreach (McpServerTool tool in tools)
            {
                string name = tool.ProtocolTool.Name;
                McpScopeAttribute? scope = tool.Metadata.OfType<McpScopeAttribute>().FirstOrDefault();
                if (scope == null)
                    continue;

                bool known = scope.Scope == McpScopes.Identity || McpScopes.TryGet(scope.Scope, out _);
                if (!known)
                    throw new InvalidOperationException($"Outil MCP '{name}' : scope inconnu '{scope.Scope}'.");

                bool isWrite = McpScopes.TryGet(scope.Scope, out McpScopeDefinition def) && def.IsWrite;
                if (!_byName.TryAdd(name, new McpToolEntry(name, scope.Scope, isWrite)))
                    throw new InvalidOperationException($"Outil MCP en double : '{name}'.");
            }
        }

        public IReadOnlyCollection<McpToolEntry> All => _byName.Values;

        public bool TryGet(string? toolName, out McpToolEntry entry)
        {
            if (toolName != null && _byName.TryGetValue(toolName, out McpToolEntry? found))
            {
                entry = found;
                return true;
            }

            entry = null!;
            return false;
        }

        /// <summary>Outil connu du catalogue ET dont le scope est effectif pour l'appelant.</summary>
        public bool IsAllowed(string? toolName, McpCaller? caller) =>
            caller != null && TryGet(toolName, out McpToolEntry entry) && caller.Has(entry.Scope);

        public IReadOnlyList<string> ToolsFor(McpCaller caller) =>
            _byName.Values.Where(e => caller.Has(e.Scope)).Select(e => e.Name).Order(StringComparer.Ordinal).ToList();
    }
}
