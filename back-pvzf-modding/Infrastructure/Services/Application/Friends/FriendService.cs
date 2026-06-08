using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Friends
{
    public class FriendRequestService : IFriendRequestService
    {
        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;

        public FriendRequestService(AppDbContext context, INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<ServiceResult> SendRequest(int senderId, int targetId)
        {
            if (senderId == targetId)
                return ServiceResult.Fail("Impossible de vous ajouter vous-même.");

            bool targetExists = await _context.Users.AnyAsync(u => u.Id == targetId);
            if (!targetExists)
                return ServiceResult.Fail("Utilisateur introuvable.");

            FriendRequest? directRequest = await _context.FriendRequests
                .FirstOrDefaultAsync(fr =>
                    fr.RequestSenderId == senderId &&
                    fr.RequestGetterId == targetId);

            if (directRequest != null)
            {
                return directRequest.IsAccepted switch
                {
                    null => ServiceResult.Fail("Demande déjà envoyée."),
                    true => ServiceResult.Fail("Vous êtes déjà amis."),
                    false => ServiceResult.Fail("Demande déjà refusée. Annulez-la avant d'en renvoyer une."),
                };
            }

            FriendRequest? reverseRequest = await _context.FriendRequests
                .FirstOrDefaultAsync(fr =>
                    fr.RequestSenderId == targetId &&
                    fr.RequestGetterId == senderId);

            if (reverseRequest != null)
            {
                if (reverseRequest.IsAccepted == true)
                    return ServiceResult.Fail("Vous êtes déjà amis.");

                if (reverseRequest.IsAccepted == null)
                {
                    reverseRequest.IsAccepted = true;
                    await _context.SaveChangesAsync();
                    return ServiceResult.Ok("Demande acceptée automatiquement.");
                }

                if (reverseRequest.IsAccepted == false)
                {
                    reverseRequest.IsAccepted = true;
                    await _context.SaveChangesAsync();
                    return ServiceResult.Ok("Ancienne demande acceptée.");
                }
            }

            FriendRequest request = new FriendRequest
            {
                RequestSenderId = senderId,
                RequestGetterId = targetId,
                CreatedAt = DateTime.UtcNow,
                IsAccepted = null
            };

            _context.FriendRequests.Add(request);
            await _context.SaveChangesAsync();

            string? senderName = await _context.Users
                .Where(u => u.Id == senderId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync();

            await _notificationService.CreateAsync(
                targetId,
                NotificationTypes.FriendRequest,
                "/friend",
                new Dictionary<string, string?> { ["actorName"] = senderName });

            return ServiceResult.Ok("Demande d'ami envoyée.");
        }

        public async Task<ServiceResult> AcceptRequest(int currentUserId, int senderId)
        {
            FriendRequest? request = await _context.FriendRequests
                .FirstOrDefaultAsync(fr =>
                    fr.RequestSenderId == senderId &&
                    fr.RequestGetterId == currentUserId);

            if (request == null)
                return ServiceResult.Fail("Demande introuvable.");

            if (request.IsAccepted == true)
                return ServiceResult.Fail("Cette demande est déjà acceptée.");

            request.IsAccepted = true;
            await _context.SaveChangesAsync();

            // L'acteur de la notif est celui qui accepte (currentUserId).
            string? accepterName = await _context.Users
                .Where(u => u.Id == currentUserId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync();

            await _notificationService.CreateAsync(
                senderId,
                NotificationTypes.FriendAccept,
                "/friend",
                new Dictionary<string, string?> { ["actorName"] = accepterName });

            return ServiceResult.Ok("Demande d'ami acceptée.");
        }

        public async Task<ServiceResult> RejectRequest(int currentUserId, int senderId)
        {
            FriendRequest? request = await _context.FriendRequests
                .FirstOrDefaultAsync(fr =>
                    fr.RequestSenderId == senderId &&
                    fr.RequestGetterId == currentUserId);

            if (request == null)
                return ServiceResult.Fail("Demande introuvable.");

            if (request.IsAccepted == true)
                return ServiceResult.Fail("Impossible de refuser une demande déjà acceptée.");

            request.IsAccepted = false;
            await _context.SaveChangesAsync();

            return ServiceResult.Ok("Demande d'ami refusée.");
        }

        public async Task<ServiceResult> CancelRequest(int currentUserId, int targetId)
        {
            FriendRequest? request = await _context.FriendRequests
                .FirstOrDefaultAsync(fr =>
                    fr.RequestSenderId == currentUserId &&
                    fr.RequestGetterId == targetId);

            if (request == null)
                return ServiceResult.Fail("Demande introuvable.");

            _context.FriendRequests.Remove(request);
            await _context.SaveChangesAsync();

            return ServiceResult.Ok("Demande supprimée.");
        }

        public async Task<List<UserPreview>> GetFriends(int currentUserId)
        {
            return await _context.FriendRequests
                .Where(fr =>
                    fr.IsAccepted == true &&
                    (fr.RequestSenderId == currentUserId || fr.RequestGetterId == currentUserId))
                .Select(fr => fr.RequestSenderId == currentUserId
                    ? fr.RequestGetter
                    : fr.RequestSender)
                .Select(u => new UserPreview(u.Id, u.Slug, u.Username, u.PdpPath, u.Role, u.SupporterSince))
                .ToListAsync();
        }

        public async Task<List<FriendRequestDto>> GetReceivedRequests(int currentUserId)
        {
            return await _context.FriendRequests
                .Where(fr => fr.RequestGetterId == currentUserId && fr.IsAccepted == null)
                .OrderByDescending(fr => fr.CreatedAt)
                .Select(fr => new FriendRequestDto(
                    fr.RequestSenderId,
                    fr.RequestGetterId,
                    fr.CreatedAt,
                    fr.IsAccepted,
                    new UserPreview(
                        fr.RequestSender.Id,
                        fr.RequestSender.Slug,
                        fr.RequestSender.Username,
                        fr.RequestSender.PdpPath,
                        fr.RequestSender.Role,
                        fr.RequestSender.SupporterSince),
                    null
                ))
                .ToListAsync();
        }

        public async Task<List<FriendRequestDto>> GetSentRequests(int currentUserId)
        {
            return await _context.FriendRequests
                .Where(fr => fr.RequestSenderId == currentUserId)
                .OrderByDescending(fr => fr.CreatedAt)
                .Select(fr => new FriendRequestDto(
                    fr.RequestSenderId,
                    fr.RequestGetterId,
                    fr.CreatedAt,
                    fr.IsAccepted,
                    null,
                    new UserPreview(
                        fr.RequestGetter.Id,
                        fr.RequestGetter.Slug,
                        fr.RequestGetter.Username,
                        fr.RequestGetter.PdpPath,
                        fr.RequestGetter.Role,
                        fr.RequestGetter.SupporterSince)
                ))
                .ToListAsync();
        }

        public async Task<ServiceResult> RemoveFriend(int currentUserId, int targetId)
        {
            var relation = await _context.FriendRequests
                .FirstOrDefaultAsync(fr =>
                    fr.IsAccepted == true &&
                    (
                        (fr.RequestSenderId == currentUserId && fr.RequestGetterId == targetId) ||
                        (fr.RequestSenderId == targetId && fr.RequestGetterId == currentUserId)
                    ));

            if (relation == null)
                return ServiceResult.Fail("Relation d'amitié introuvable.");

            _context.FriendRequests.Remove(relation);
            await _context.SaveChangesAsync();

            return ServiceResult.Ok("Ami supprimé.");
        }
    

    }
}
