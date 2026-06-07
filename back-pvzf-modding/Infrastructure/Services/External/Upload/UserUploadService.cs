using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    public class UserUploadService : IUserUploadService
    {
        private readonly IFileUploadService _fileUploadService;

        public UserUploadService(IFileUploadService fileUploadService)
        {
            _fileUploadService = fileUploadService;
        }

        public async Task<string> UpdatePdpAsync(IFormFile file, User user)
        {
            string[] allowedExtensions = new[] { ".jpg", ".jpeg", ".png" };
            long maxSizeBytes = 5 * 1024 * 1024; // 5MB
            string targetFolder = "uploads/profile-pictures";
            string fileName = ParsePdpFile(file.FileName, user.Id.ToString());

            return await _fileUploadService.UploadAsync(file, targetFolder, allowedExtensions, maxSizeBytes, fileName);
        }

        private string ParsePdpFile(string fileName, string userName)
        {
            string extension = Path.GetExtension(fileName);
            return $"{userName}_pdp{extension}";
        }
    }
} 