using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Admin;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    /// <summary>
    /// Stub virtuel d'<see cref="IAdminUserService"/> : valeurs neutres pilotables champ par champ.
    /// Les tests surchargent ou ajustent les propriétés selon le scénario.
    /// </summary>
    public class StubAdminUserService : IAdminUserService
    {
        public User? TrackedUser;
        public bool Exists = true;
        public string? Role = Roles_User;
        public List<int> SuperAdminIds = new();
        public bool SaveChangesCalled;
        public User? DeletedUser;

        private const string Roles_User = "USER";

        public virtual Task<User?> FindTrackedByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct = default)
            => Task.FromResult(TrackedUser);

        public virtual Task SaveChangesAsync(CancellationToken ct = default)
        {
            SaveChangesCalled = true;
            return Task.CompletedTask;
        }

        public virtual Task DeleteAsync(User user, CancellationToken ct = default)
        {
            DeletedUser = user;
            return Task.CompletedTask;
        }

        public virtual Task<bool> ExistsAsync(int userId, CancellationToken ct = default) => Task.FromResult(Exists);

        public virtual Task<string?> GetRoleAsync(int userId, CancellationToken ct = default) => Task.FromResult(Role);

        public virtual Task<List<int>> GetSuperAdminIdsAsync(CancellationToken ct = default) => Task.FromResult(SuperAdminIds);
    }

    /// <summary>Enregistreur minimal d'<see cref="BoilerplateJWT.Infrastructure.Services.External.Logger.IAuditLogger"/>.</summary>
    public sealed class RecordingAuditLogger : BoilerplateJWT.Infrastructure.Services.External.Logger.IAuditLogger
    {
        public List<(string action, int? userId, string message)> Entries { get; } = new();

        public Task LogAsync(string action, int? userId, string message)
        {
            Entries.Add((action, userId, message));
            return Task.CompletedTask;
        }

        public Task LogAsync(BoilerplateJWT.Infrastructure.Services.External.Logger.AuditLogEntry entry)
        {
            Entries.Add((entry.Action ?? string.Empty, entry.UserId, entry.Message ?? string.Empty));
            return Task.CompletedTask;
        }
    }
}
