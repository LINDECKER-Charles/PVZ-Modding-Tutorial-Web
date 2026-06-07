using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    public interface IUserUploadService
    {
        public Task<string> UpdatePdpAsync(IFormFile file, User user);
    }
} 