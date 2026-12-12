using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(200, 1)]
    [ApiController]
    [Route("api/admin/audit-logs")]
    public class AdminAuditLogController : ControllerBase
    {
        private readonly IAuditLogReader _reader;
        private readonly IAdminUserService _adminUserService;

        public AdminAuditLogController(IAuditLogReader reader, IAdminUserService adminUserService)
        {
            _reader = reader;
            _adminUserService = adminUserService;
        }

        [HttpGet]
        public async Task<IActionResult> Query(
            [FromQuery] int? userId,
            [FromQuery] string? action,
            [FromQuery(Name = "method")] string[]? method,
            [FromQuery] string? path,
            [FromQuery] string? ip,
            [FromQuery] int? status,
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int limit = 50,
            [FromQuery] int offset = 0,
            CancellationToken ct = default)
        {
            // A non-super-admin is never allowed to read a super-admin's trail.
            AuditLogScope scope = await AuditLogVisibility.ResolveAsync(
                _adminUserService, Roles.RoleOf(User), userId, ct);
            if (scope.Forbidden)
                return Forbid();

            AuditLogPage page = await _reader.QueryAsync(
                new AuditLogQuery
                {
                    UserId = userId,
                    Action = action,
                    Methods = method?.Where(m => !string.IsNullOrWhiteSpace(m)).ToList(),
                    Path = path,
                    Ip = ip,
                    Status = status,
                    From = from,
                    To = to,
                    Limit = limit,
                    Offset = offset,
                    ExcludeUserIds = scope.ExcludedUserIds
                },
                ct
            );

            return Ok(page);
        }
    }
}
