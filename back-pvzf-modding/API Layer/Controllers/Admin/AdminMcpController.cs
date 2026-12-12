using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Mcp;
using BoilerplateJWT.API_Layer.Mcp;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Mcp;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    /// <summary>
    /// Administration des connexions IA (MCP) : configuration, jetons d'accès (création, liste,
    /// révocation) et journal d'utilisation. Réservé ADMIN+ ; chacun gère ses propres jetons, le
    /// SUPER_ADMIN peut consulter et révoquer ceux de tous (réponse à incident).
    /// </summary>
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(120, 1)]
    [ApiController]
    [Route("api/admin/mcp")]
    public class AdminMcpController : ControllerBase
    {
        private readonly IMcpTokenService _tokens;
        private readonly McpToolCatalog _catalog;
        private readonly IOptionsMonitor<McpOptions> _options;

        public AdminMcpController(IMcpTokenService tokens, McpToolCatalog catalog, IOptionsMonitor<McpOptions> options)
        {
            _tokens = tokens;
            _catalog = catalog;
            _options = options;
        }

        [HttpGet("config")]
        public IActionResult GetConfig()
        {
            McpOptions options = _options.CurrentValue;
            int rank = Roles.Rank(Roles.RoleOf(User));

            return Ok(new McpConfigDto(
                options.Enabled,
                McpOptions.EndpointPath,
                options.MaxTokenLifetimeDays,
                Math.Clamp(options.DefaultTokenLifetimeDays, 1, Math.Max(1, options.MaxTokenLifetimeDays)),
                options.MaxActiveTokensPerOwner,
                McpScopes.All
                    .Select(s => new McpScopeDto(s.Name, s.Domain, s.Action, s.IsWrite, s.MinRole, rank >= Roles.Rank(s.MinRole)))
                    .ToList(),
                McpScopes.Presets,
                _catalog.All
                    .OrderBy(t => t.Name, StringComparer.Ordinal)
                    .Select(t => new McpToolDto(t.Name, t.Scope, !t.IsWrite))
                    .ToList()));
        }

        [HttpGet("tokens")]
        public async Task<IActionResult> List([FromQuery] bool all = false, CancellationToken ct = default) =>
            Ok(await _tokens.ListAsync(User.GetUserId(), Roles.RoleOf(User), all, ct));

        [HttpPost("tokens")]
        [RateLimit(10, 1)]
        public async Task<IActionResult> Create([FromBody] CreateMcpTokenRequest request, CancellationToken ct)
        {
            ServiceResult<McpTokenCreated> result =
                await _tokens.CreateAsync(User.GetUserId(), Roles.RoleOf(User), request, ct);
            if (!result.Success)
                return BadRequest(new { message = result.Message });

            // Le secret n'est jamais mis en cache intermédiaire.
            Response.Headers.CacheControl = "no-store";
            return Ok(result.Data);
        }

        [HttpDelete("tokens/{id:int}")]
        [RateLimit(30, 1)]
        public async Task<IActionResult> Revoke(int id, CancellationToken ct)
        {
            ServiceResult result = await _tokens.RevokeAsync(User.GetUserId(), Roles.RoleOf(User), id, ct);
            return result.Success ? Ok(new { message = result.Message }) : NotFound(new { message = result.Message });
        }

        [HttpGet("tokens/{id:int}/usage")]
        public async Task<IActionResult> Usage(
            int id, [FromQuery] int limit = 50, [FromQuery] int offset = 0, CancellationToken ct = default)
        {
            ServiceResult<McpUsagePage> result =
                await _tokens.GetUsageAsync(User.GetUserId(), Roles.RoleOf(User), id, limit, offset, ct);
            return result.Success ? Ok(result.Data) : NotFound(new { message = result.Message });
        }
    }
}
