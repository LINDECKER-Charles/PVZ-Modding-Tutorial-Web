using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using UserEntity = BoilerplateJWT.Domain.Entities.Users.User;

namespace BoilerplateJWT.Infrastructure.Repositories.Users
{
    public interface IUserRepository
    {
        Task<PagedResult<UsersInfo>> GetAllForAdminAsync(AdminUsersQuery query);
        Task<UsersInfo?> GetByEmailForAdminAsync(string email);
        Task<UserEntity?> FindByEmailAsync(string email);

        /// <summary>
        /// Recherche un utilisateur par slug (normalisé : trim + lower-invariant).
        /// Lecture sans suivi de changement (<c>AsNoTracking</c>).
        /// </summary>
        Task<UserEntity?> FindBySlugAsync(string slug, CancellationToken ct = default);
    }

}
