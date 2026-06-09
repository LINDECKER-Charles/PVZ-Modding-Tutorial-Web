using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Friends;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Friends
{
    /// <summary>
    /// Tests de <see cref="FriendRequestService"/> sur EF InMemory : envoi (auto-accept sur
    /// demande inverse, doublons, états refusés), accept/reject/cancel, listes (amis, reçues,
    /// envoyées) et suppression d'ami. Notifications vérifiées via un double enregistreur.
    /// </summary>
    public sealed class FriendRequestServiceTests : IDisposable
    {
        private const int Alice = 1;
        private const int Bob = 2;
        private const int Carol = 3;

        private readonly AppDbContext _db;
        private readonly RecordingNotificationService _notifications = new();
        private readonly FriendRequestService _service;

        public FriendRequestServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"friends-tests-{Guid.NewGuid()}")
                .Options;

            _db = new AppDbContext(options);
            _db.Users.AddRange(NewUser(Alice, "alice"), NewUser(Bob, "bob"), NewUser(Carol, "carol"));
            _db.SaveChanges();

            _service = new FriendRequestService(_db, _notifications);
        }

        private static User NewUser(int id, string slug) => new()
        {
            Id = id, Email = $"{slug}@t", Slug = slug, Username = slug, Password = "x", Role = Roles.User
        };

        private void SeedRequest(int sender, int getter, bool? accepted) =>
            _db.FriendRequests.Add(new FriendRequest
            {
                RequestSenderId = sender, RequestGetterId = getter, IsAccepted = accepted, CreatedAt = DateTime.UtcNow
            });

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        // ---- Send ----

        [Fact]
        public async Task Send_Self_Fails()
        {
            ServiceResult r = await _service.SendRequest(Alice, Alice);
            Assert.False(r.Success);
        }

        [Fact]
        public async Task Send_UnknownTarget_Fails()
        {
            ServiceResult r = await _service.SendRequest(Alice, 999);
            Assert.False(r.Success);
        }

        [Fact]
        public async Task Send_New_PersistsPending_AndNotifiesTarget()
        {
            ServiceResult r = await _service.SendRequest(Alice, Bob);

            Assert.True(r.Success);
            FriendRequest fr = await _db.FriendRequests.SingleAsync();
            Assert.Equal(Alice, fr.RequestSenderId);
            Assert.Equal(Bob, fr.RequestGetterId);
            Assert.Null(fr.IsAccepted);

            (int userId, string type, _, _) = _notifications.Created.Single();
            Assert.Equal(Bob, userId);
            Assert.Equal(NotificationTypes.FriendRequest, type);
        }

        [Fact]
        public async Task Send_DirectPending_Fails()
        {
            SeedRequest(Alice, Bob, null);
            await _db.SaveChangesAsync();

            Assert.False((await _service.SendRequest(Alice, Bob)).Success);
        }

        [Fact]
        public async Task Send_AlreadyFriends_Fails()
        {
            SeedRequest(Alice, Bob, true);
            await _db.SaveChangesAsync();

            Assert.False((await _service.SendRequest(Alice, Bob)).Success);
        }

        [Fact]
        public async Task Send_DirectRejected_Fails()
        {
            SeedRequest(Alice, Bob, false);
            await _db.SaveChangesAsync();

            Assert.False((await _service.SendRequest(Alice, Bob)).Success);
        }

        [Fact]
        public async Task Send_ReverseAccepted_ReportsAlreadyFriends()
        {
            SeedRequest(Bob, Alice, true);
            await _db.SaveChangesAsync();

            Assert.False((await _service.SendRequest(Alice, Bob)).Success);
        }

        [Fact]
        public async Task Send_ReversePending_AutoAccepts()
        {
            SeedRequest(Bob, Alice, null);
            await _db.SaveChangesAsync();

            ServiceResult r = await _service.SendRequest(Alice, Bob);

            Assert.True(r.Success);
            FriendRequest fr = await _db.FriendRequests.SingleAsync();
            Assert.True(fr.IsAccepted); // demande inverse acceptée, pas de doublon créé
            Assert.Equal(1, await _db.FriendRequests.CountAsync());
        }

        [Fact]
        public async Task Send_ReverseRejected_ReAcceptsExisting()
        {
            SeedRequest(Bob, Alice, false);
            await _db.SaveChangesAsync();

            ServiceResult r = await _service.SendRequest(Alice, Bob);

            Assert.True(r.Success);
            FriendRequest fr = await _db.FriendRequests.SingleAsync();
            Assert.True(fr.IsAccepted);
        }

        // ---- Accept / Reject / Cancel ----

        [Fact]
        public async Task Accept_Unknown_Fails()
        {
            Assert.False((await _service.AcceptRequest(Alice, Bob)).Success);
        }

        [Fact]
        public async Task Accept_Pending_SetsAccepted_AndNotifiesSender()
        {
            SeedRequest(Bob, Alice, null);
            await _db.SaveChangesAsync();

            ServiceResult r = await _service.AcceptRequest(Alice, Bob);

            Assert.True(r.Success);
            FriendRequest fr = await _db.FriendRequests.SingleAsync();
            Assert.True(fr.IsAccepted);
            (int userId, string type, _, _) = _notifications.Created.Single();
            Assert.Equal(Bob, userId);
            Assert.Equal(NotificationTypes.FriendAccept, type);
        }

        [Fact]
        public async Task Accept_AlreadyAccepted_Fails()
        {
            SeedRequest(Bob, Alice, true);
            await _db.SaveChangesAsync();

            Assert.False((await _service.AcceptRequest(Alice, Bob)).Success);
        }

        [Fact]
        public async Task Reject_Pending_SetsRejected()
        {
            SeedRequest(Bob, Alice, null);
            await _db.SaveChangesAsync();

            ServiceResult r = await _service.RejectRequest(Alice, Bob);

            Assert.True(r.Success);
            Assert.False((await _db.FriendRequests.SingleAsync()).IsAccepted);
        }

        [Fact]
        public async Task Reject_AlreadyAccepted_Fails()
        {
            SeedRequest(Bob, Alice, true);
            await _db.SaveChangesAsync();

            Assert.False((await _service.RejectRequest(Alice, Bob)).Success);
        }

        [Fact]
        public async Task Reject_Unknown_Fails()
        {
            Assert.False((await _service.RejectRequest(Alice, Bob)).Success);
        }

        [Fact]
        public async Task Cancel_RemovesRequest()
        {
            SeedRequest(Alice, Bob, null);
            await _db.SaveChangesAsync();

            ServiceResult r = await _service.CancelRequest(Alice, Bob);

            Assert.True(r.Success);
            Assert.Equal(0, await _db.FriendRequests.CountAsync());
        }

        [Fact]
        public async Task Cancel_Unknown_Fails()
        {
            Assert.False((await _service.CancelRequest(Alice, Bob)).Success);
        }

        // ---- Lists ----

        [Fact]
        public async Task GetFriends_ReturnsAcceptedBothDirections()
        {
            SeedRequest(Alice, Bob, true);    // Alice -> Bob
            SeedRequest(Carol, Alice, true);  // Carol -> Alice
            SeedRequest(Alice, Carol, null);  // pending, ignoré ailleurs
            await _db.SaveChangesAsync();

            List<UserPreview> friends = await _service.GetFriends(Alice);

            Assert.Equal(2, friends.Count);
            Assert.Contains(friends, f => f.Id == Bob);
            Assert.Contains(friends, f => f.Id == Carol);
        }

        [Fact]
        public async Task GetReceivedRequests_OnlyPendingForUser()
        {
            SeedRequest(Bob, Alice, null);    // reçue, pending
            SeedRequest(Carol, Alice, true);  // déjà acceptée -> exclue
            await _db.SaveChangesAsync();

            List<FriendRequestDto> received = await _service.GetReceivedRequests(Alice);

            FriendRequestDto dto = Assert.Single(received);
            Assert.Equal(Bob, dto.RequestSenderId);
            Assert.NotNull(dto.RequestSender);
            Assert.Null(dto.RequestGetter);
        }

        [Fact]
        public async Task GetSentRequests_ReturnsAllSentByUser()
        {
            SeedRequest(Alice, Bob, null);
            SeedRequest(Alice, Carol, false);
            await _db.SaveChangesAsync();

            List<FriendRequestDto> sent = await _service.GetSentRequests(Alice);

            Assert.Equal(2, sent.Count);
            Assert.All(sent, s => Assert.NotNull(s.RequestGetter));
        }

        [Fact]
        public async Task RemoveFriend_RemovesAcceptedRelation_EitherDirection()
        {
            SeedRequest(Bob, Alice, true);
            await _db.SaveChangesAsync();

            ServiceResult r = await _service.RemoveFriend(Alice, Bob);

            Assert.True(r.Success);
            Assert.Equal(0, await _db.FriendRequests.CountAsync());
        }

        [Fact]
        public async Task RemoveFriend_NoRelation_Fails()
        {
            Assert.False((await _service.RemoveFriend(Alice, Bob)).Success);
        }

        private sealed class RecordingNotificationService : INotificationService
        {
            public List<(int userId, string type, string? link, IReadOnlyDictionary<string, string?>? metadata)> Created { get; } = new();

            public Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null)
            {
                Created.Add((userId, type, link, metadata));
                return Task.CompletedTask;
            }

            public Task CreateAsync(int userId, string type, string message, string? link = null)
            {
                Created.Add((userId, type, link, null));
                return Task.CompletedTask;
            }

            public Task<PagedResult<NotificationDto>> ListForUser(int userId, int limit, int offset) => throw new NotSupportedException();
            public Task<int> CountUnread(int userId) => throw new NotSupportedException();
            public Task<bool> MarkRead(int userId, int notificationId) => throw new NotSupportedException();
            public Task MarkAllRead(int userId) => throw new NotSupportedException();
            public Task MarkAsReadAsync(int userId, int notificationId) => throw new NotSupportedException();
            public Task MarkAllAsReadAsync(int userId) => throw new NotSupportedException();
            public Task ClearAllAsync(int userId) => throw new NotSupportedException();
            public Task<List<Notification>> GetUserNotifications(int userId) => throw new NotSupportedException();
        }
    }
}
