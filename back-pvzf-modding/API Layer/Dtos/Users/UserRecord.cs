
namespace BoilerplateJWT.API_Layer.Dtos.Users
{
    public record UpdateUserRequest(string? Username, string? Password, string? Email);
    public record UpdateUserAdminRequest(
        string? Username,
        string? Password,
        string? Email);

    public record UpdateUserRoleRequest(string Role);
    public record UsersInfo(
        int Id,
        string Email,
        string? Username,
        string Role,
        bool IsVerified,
        DateTime CreatedAt
    );

    public record AdminUsersQuery(
        int Limit,
        int Offset,
        string? Search,
        string? Role,
        bool? Verified
    );

    public record UpdateSlugRequest(string Slug);
    public record UpdateVisibilityRequest(bool IsPublic);
    public record UpdateLanguageRequest(string Language);

    public record PublicProfileResponse(
        string Slug,
        string? Username,
        string? PdpPath,
        DateTime CreatedAt,
        DateTime? SupporterSince,
        int Reputation
    );

    public record UserPreview(
        int Id,
        string Slug,
        string? Username,
        string? PdpPath,
        string Role,
        DateTime? SupporterSince
    );

    public record FriendRequestDto(
        int RequestSenderId,
        int RequestGetterId,
        DateTime CreatedAt,
        bool? IsAccepted,
        UserPreview? RequestSender,
        UserPreview? RequestGetter
    );
}
