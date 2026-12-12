using System.Diagnostics;
using System.Globalization;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BoilerplateJWT.API_Layer.Mcp
{
    /// <summary>
    /// Filtres de requêtes MCP : autorisation par scope (liste ET appel), limitation des écritures,
    /// audit de chaque appel d'outil et conversion des exceptions en erreurs d'outil propres.
    /// </summary>
    public static class McpToolFilters
    {
        /// <summary><c>tools/list</c> : ne montre que les outils dont le scope est effectif pour le jeton.</summary>
        public static McpRequestHandler<ListToolsRequestParams, ListToolsResult> ListTools(
            McpRequestHandler<ListToolsRequestParams, ListToolsResult> next) =>
            async (context, ct) =>
            {
                ListToolsResult result = await next(context, ct);
                McpToolCatalog catalog = context.Services!.GetRequiredService<McpToolCatalog>();
                McpCaller? caller = McpCaller.FromPrincipal(context.User);

                result.Tools = result.Tools.Where(t => catalog.IsAllowed(t.Name, caller)).ToList();
                return result;
            };

        /// <summary>
        /// <c>tools/call</c> : revérifie le scope côté serveur (un outil masqué reste refusé même appelé
        /// directement), plafonne les écritures par jeton, journalise l'appel et neutralise les exceptions.
        /// </summary>
        public static McpRequestHandler<CallToolRequestParams, CallToolResult> CallTool(
            McpRequestHandler<CallToolRequestParams, CallToolResult> next) =>
            async (context, ct) =>
            {
                IServiceProvider services = context.Services!;
                McpToolCatalog catalog = services.GetRequiredService<McpToolCatalog>();
                McpResponder responder = services.GetRequiredService<McpResponder>();
                McpCaller? caller = McpCaller.FromPrincipal(context.User);
                string toolName = context.Params?.Name ?? string.Empty;

                Stopwatch watch = Stopwatch.StartNew();
                string outcome;
                CallToolResult result;

                if (caller == null)
                    return responder.Error("Unauthenticated MCP request.");

                if (!catalog.TryGet(toolName, out McpToolEntry entry) || !caller.Has(entry.Scope))
                {
                    // Même message pour « inexistant » et « hors scope » : pas d'énumération des outils.
                    outcome = "denied";
                    result = responder.Error($"Tool '{Truncate(toolName, 64)}' is unknown or not allowed for this token.");
                }
                else if (entry.IsWrite && !WriteAllowed(services, caller))
                {
                    outcome = "rate_limited";
                    result = responder.Error("Write rate limit reached for this token; retry in a minute.");
                }
                else
                {
                    try
                    {
                        result = await next(context, ct);
                        outcome = result.IsError == true ? "error" : "ok";
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (ArgumentException ex)
                    {
                        // Validations applicatives (upload : taille, extension, signature…) : message métier.
                        outcome = "invalid";
                        result = responder.Error(ex.Message);
                    }
                    catch (McpException ex)
                    {
                        outcome = "error";
                        result = responder.Error(ex.Message);
                    }
                    catch (Exception ex)
                    {
                        outcome = "failed";
                        services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(McpToolFilters))
                            .LogError(ex, "MCP tool {Tool} failed (token {TokenId})", toolName, caller.TokenId);
                        result = responder.Error("Internal error while executing the tool.");
                    }
                }

                watch.Stop();
                await AuditAsync(services, caller, toolName, outcome, watch.ElapsedMilliseconds, context.Params?.Arguments);
                return result;
            };

        private static bool WriteAllowed(IServiceProvider services, McpCaller caller)
        {
            McpOptions options = services.GetRequiredService<IOptionsMonitor<McpOptions>>().CurrentValue;
            return services.GetRequiredService<IRateLimiter>().IsAllowed(
                $"mcp:write:{caller.TokenId}", options.WriteCallsPerMinute, TimeSpan.FromMinutes(1));
        }

        private static async Task AuditAsync(
            IServiceProvider services, McpCaller caller, string tool, string outcome, long durationMs,
            IDictionary<string, System.Text.Json.JsonElement>? arguments)
        {
            string message = string.Create(CultureInfo.InvariantCulture,
                $"{McpAudit.TokenTag(caller.TokenId)}tool={Truncate(tool, 64)} outcome={outcome} " +
                $"durationMs={durationMs} args={McpArgumentSummary.Summarize(arguments)}");
            try
            {
                await services.GetRequiredService<IAuditLogger>().LogAsync(McpAudit.ToolCall, caller.OwnerId, message);
            }
            catch (Exception ex)
            {
                // L'audit ne doit jamais faire échouer un appel d'outil.
                services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(McpToolFilters))
                    .LogWarning(ex, "MCP audit write failed");
            }
        }

        private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
    }
}
