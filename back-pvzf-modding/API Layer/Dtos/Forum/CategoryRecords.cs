namespace BoilerplateJWT.API_Layer.Dtos.Forum
{
    // --- Sorties ---

    public record CategoryDto(int Id, string Slug, string Name, string? Description, int Order);

    public record TagDto(int Id, string Slug, string Name);

    // --- Entrées ---

    public record CreateCategoryRequest(string Name, string? Description, int Order);

    public record UpdateCategoryRequest(string? Name, string? Description, int? Order);

    public record CreateTagRequest(string Name);
}
