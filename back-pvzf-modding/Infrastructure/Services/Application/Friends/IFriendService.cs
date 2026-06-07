using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.Infrastructure.Services.Application.Friends
{
    public interface IFriendRequestService
    {
        Task<ServiceResult> SendRequest(int senderId, int targetId);
        Task<ServiceResult> AcceptRequest(int currentUserId, int senderId);
        Task<ServiceResult> RejectRequest(int currentUserId, int senderId);
        Task<ServiceResult> CancelRequest(int currentUserId, int targetId);

        Task<List<UserPreview>> GetFriends(int currentUserId);
        Task<List<FriendRequestDto>> GetReceivedRequests(int currentUserId);
        Task<List<FriendRequestDto>> GetSentRequests(int currentUserId);
        Task<ServiceResult> RemoveFriend(int currentUserId, int targetId);
    }
}
