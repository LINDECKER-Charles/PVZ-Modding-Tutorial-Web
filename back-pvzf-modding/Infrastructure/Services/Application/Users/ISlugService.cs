namespace BoilerplateJWT.Infrastructure.Services.Application.Users
{
    public interface ISlugService
    {
        string Normalize(string input);
        Task<string> GenerateUniqueSlugAsync(string baseName, CancellationToken ct = default);
        Task<string> GenerateUniqueTopicSlugAsync(string title, CancellationToken ct = default);
        bool IsValidUserProvidedSlug(string slug);
        Task<bool> IsSlugTakenAsync(string slug, int? excludeUserId = null, CancellationToken ct = default);
    }
}
