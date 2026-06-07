using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(200, 1)]
    [ApiController]
    [Route("api/admin/audit-logs")]
    public class AdminAuditLogController : ControllerBase
    {
        private readonly IAuditLogReader _reader;
        private readonly AppDbContext _context;

        public AdminAuditLogController(IAuditLogReader reader, AppDbContext context)
        {
            _reader = reader;
            _context = context;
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
            bool isSuperAdmin = Roles.RoleOf(User) == Roles.SuperAdmin;

            HashSet<int>? excludedIds = null;

            if (!isSuperAdmin)
            {
                // A non-super-admin is never allowed to read a super-admin's trail.
                List<int> superAdminIds = await _context.Users
                    .Where(u => u.Role == Roles.SuperAdmin)
                    .Select(u => u.Id)
                    .ToListAsync(ct);

                if (userId.HasValue && superAdminIds.Contains(userId.Value))
                    return Forbid();

                if (superAdminIds.Count > 0)
                    excludedIds = superAdminIds.ToHashSet();
            }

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
                    ExcludeUserIds = excludedIds
                },
                ct
            );

            return Ok(page);
        }
    }
}
