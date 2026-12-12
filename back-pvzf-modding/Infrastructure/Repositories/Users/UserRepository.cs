using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using Microsoft.EntityFrameworkCore;
using UserEntity = BoilerplateJWT.Domain.Entities.Users.User;

namespace BoilerplateJWT.Infrastructure.Repositories.Users
{
    public sealed class UserRepository : IUserRepository
    {
        private const int MaxLimit = 100;
        private const int DefaultLimit = 20;

        private readonly AppDbContext _context;

        public UserRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<PagedResult<UsersInfo>> GetAllForAdminAsync(AdminUsersQuery query)
        {
            int limit = Math.Clamp(query.Limit <= 0 ? DefaultLimit : query.Limit, 1, MaxLimit);
            int offset = Math.Max(0, query.Offset);

            IQueryable<UserEntity> filtered = _context.Users.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                string term = query.Search.Trim().ToLower();
                filtered = filtered.Where(u =>
                    (query.SearchEmail && u.Email.ToLower().Contains(term))
                    || (u.Username != null && u.Username.ToLower().Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(query.Role))
            {
                string role = query.Role.Trim().ToUpper();
                filtered = filtered.Where(u => u.Role == role);
            }

            if (query.Verified.HasValue)
                filtered = filtered.Where(u => u.IsVerified == query.Verified.Value);

            int total = await filtered.CountAsync();

            List<UsersInfo> items = await filtered
                .OrderBy(u => u.Id)
                .Skip(offset)
                .Take(limit)
                .Select(u => new UsersInfo(
                    u.Id,
                    u.Email,
                    u.Username,
                    u.Role,
                    u.IsVerified,
                    u.CreatedAt))
                .ToListAsync();

            return new PagedResult<UsersInfo>(items, total, limit, offset);
        }

        public Task<UsersInfo?> GetByEmailForAdminAsync(string email)
        {
            string normalized = EmailNormalizer.Normalize(email) ?? string.Empty;
            return _context.Users
                .AsNoTracking()
                .Where(u => u.Email == normalized)
                .Select(u => new UsersInfo(
                    u.Id,
                    u.Email,
                    u.Username,
                    u.Role,
                    u.IsVerified,
                    u.CreatedAt))
                .SingleOrDefaultAsync();
        }

        public Task<UserEntity?> FindByEmailAsync(string email)
        {
            string normalized = EmailNormalizer.Normalize(email) ?? string.Empty;
            return _context.Users
                .SingleOrDefaultAsync(user => user.Email == normalized);
        }

        public Task<UserEntity?> FindBySlugAsync(string slug, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return Task.FromResult<UserEntity?>(null);

            string normalized = slug.Trim().ToLowerInvariant();
            return _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Slug == normalized, ct);
        }
    }

}
