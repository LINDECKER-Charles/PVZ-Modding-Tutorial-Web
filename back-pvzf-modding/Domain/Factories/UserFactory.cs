using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Users;

namespace BoilerplateJWT.Domain.Factories
{
    public class UserFactory
    {
        public static async Task<User> CreateNewUserAsync(
            RegisterRequest request,
            ISlugService slugService,
            CancellationToken ct = default)
        {
            string seed = !string.IsNullOrWhiteSpace(request.Username)
                ? request.Username
                : request.Email.Split('@')[0];

            string slug = await slugService.GenerateUniqueSlugAsync(seed, ct);

            return new User
            {
                Email = request.Email,
                Username = request.Username,
                Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Slug = slug,
            };
        }
    }
}
