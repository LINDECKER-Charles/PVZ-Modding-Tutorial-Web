namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    public interface IFileUploadService
    {
        Task<string> UploadAsync(
            IFormFile file,
            string targetFolder,
            string[] allowedExtensions,
            long maxSizeBytes,
            string? fileName = null
        );
    }
} 