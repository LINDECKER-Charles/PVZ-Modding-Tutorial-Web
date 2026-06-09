using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin
{
    /// <summary>
    /// Accès données EF admin sur les utilisateurs, extrait de
    /// <c>AdminController</c> et <c>AdminAuditLogController</c>.
    /// </summary>
    public class AdminUserService : IAdminUserService
    {
        private readonly AppDbContext _context;

        public AdminUserService(AppDbContext context)
        {
            _context = context;
        }

        public Task<User?> FindTrackedByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct = default) =>
            _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

        public Task SaveChangesAsync(CancellationToken ct = default) =>
            _context.SaveChangesAsync(ct);

        public async Task DeleteAsync(User user, CancellationToken ct = default)
        {
            _context.Users.Remove(user);
            await _context.SaveChangesAsync(ct);
        }

        public Task<bool> ExistsAsync(int userId, CancellationToken ct = default) =>
            _context.Users.AsNoTracking().AnyAsync(u => u.Id == userId, ct);

        public Task<string?> GetRoleAsync(int userId, CancellationToken ct = default) =>
            _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Role)
                .FirstOrDefaultAsync(ct);

        public Task<List<int>> GetSuperAdminIdsAsync(CancellationToken ct = default) =>
            _context.Users
                .AsNoTracking()
                .Where(u => u.Role == Roles.SuperAdmin)
                .Select(u => u.Id)
                .ToListAsync(ct);
    }
}
