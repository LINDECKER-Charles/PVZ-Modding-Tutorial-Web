using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.API_Layer.Hubs.Core;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Messaging;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Messaging
{
    /// <summary>
    /// Tests MessagingService sur EF InMemory. Le push SignalR est avalé (NoOpHubContext)
    /// et la présence est pilotée par un tracker mutable pour exercer la branche
    /// "destinataire hors-ligne -> notification persistée".
    /// </summary>
    public class MessagingServiceTests : IDisposable
    {
        private const int AliceId = 1;
        private const int BobId = 2;
        private const int CarolId = 3;

        private readonly AppDbContext _db;
        private readonly FakePresenceTracker _presence = new();
        private readonly RecordingNotificationService _notifications = new();
        private readonly MessagingService _service;

        public MessagingServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"messaging-tests-{Guid.NewGuid()}")
                .Options;

            _db = new AppDbContext(options);
            SeedUsers();
            MessageMediaService media = new(
                _db, new NoOpFileUploadService(), new FakeWebHostEnvironment(), new HttpContextAccessor());
            _service = new MessagingService(
                _db, _notifications, _presence, new NoOpHubContext(), new AllowAllRateLimiter(),
                media, new MessagingProjections(_db, _presence, media));
        }

        private void SeedUsers()
        {
            _db.Users.AddRange(
                NewUser(AliceId, "alice"),
                NewUser(BobId, "bob"),
                NewUser(CarolId, "carol"));
            _db.SaveChanges();
        }

        private static User NewUser(int id, string slug, string role = Roles.User) => new()
        {
            Id = id,
            Email = $"{slug}@test.local",
            Slug = slug,
            Username = slug,
            Password = "x",
            Role = role
        };

        private void MakeFriends(int a, int b)
        {
            _db.FriendRequests.Add(new FriendRequest
            {
                RequestSenderId = a,
                RequestGetterId = b,
                IsAccepted = true,
                CreatedAt = DateTime.UtcNow
            });
            _db.SaveChanges();
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        // ----------------------------- GetOrCreate -----------------------------

        [Fact]
        public async Task GetOrCreate_Friends_IsIdempotent_AndStoresOrderedPair()
        {
            MakeFriends(BobId, AliceId); // sens inverse volontaire

            // Bob démarre ; puis Alice démarre : doit retrouver LA MÊME conversation.
            ServiceResult<ConversationDto> first = await _service.GetOrCreateConversation(BobId, AliceId);
            ServiceResult<ConversationDto> second = await _service.GetOrCreateConversation(AliceId, BobId);

            Assert.True(first.Success);
            Assert.True(second.Success);
            Assert.Equal(first.Data!.Id, second.Data!.Id);
            Assert.Equal(1, await _db.Conversations.CountAsync());

            Conversation conv = await _db.Conversations.SingleAsync();
            Assert.Equal(AliceId, conv.ParticipantAId); // min
            Assert.Equal(BobId, conv.ParticipantBId);   // max
        }

        [Fact]
        public async Task GetOrCreate_ExposesWhetherTheOtherUserHasAnAvatar()
        {
            MakeFriends(AliceId, BobId);
            MakeFriends(AliceId, CarolId);
            User bob = await _db.Users.SingleAsync(u => u.Id == BobId);
            bob.PdpPath = "uploads/users/2/avatar/2_pdp.webp";
            await _db.SaveChangesAsync();

            ConversationDto withAvatar = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!;
            ConversationDto placeholder = (await _service.GetOrCreateConversation(AliceId, CarolId)).Data!;

            Assert.True(withAvatar.OtherUser.HasAvatar);
            Assert.False(placeholder.OtherUser.HasAvatar);
        }

        [Fact]
        public async Task GetOrCreate_NotFriends_Fails()
        {
            ServiceResult<ConversationDto> result = await _service.GetOrCreateConversation(AliceId, BobId);

            Assert.False(result.Success);
            Assert.Equal(0, await _db.Conversations.CountAsync());
        }

        [Fact]
        public async Task GetOrCreate_PendingRequest_NotAccepted_Fails()
        {
            _db.FriendRequests.Add(new FriendRequest
            {
                RequestSenderId = AliceId,
                RequestGetterId = BobId,
                IsAccepted = null,
                CreatedAt = DateTime.UtcNow
            });
            _db.SaveChanges();

            ServiceResult<ConversationDto> result = await _service.GetOrCreateConversation(AliceId, BobId);

            Assert.False(result.Success);
        }

        [Fact]
        public async Task GetOrCreate_Self_Fails()
        {
            ServiceResult<ConversationDto> result = await _service.GetOrCreateConversation(AliceId, AliceId);
            Assert.False(result.Success);
        }

        // ----------------------------- SendMessage -----------------------------

        [Fact]
        public async Task Send_Banned_Fails()
        {
            MakeFriends(AliceId, BobId);
            int convId = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;

            ServiceResult<MessageDto> result =
                await _service.SendMessage(AliceId, Roles.Banned, convId, "salut");

            Assert.False(result.Success);
            Assert.Equal(0, await _db.Messages.CountAsync());
        }

        [Fact]
        public async Task Send_NonMember_Fails()
        {
            MakeFriends(AliceId, BobId);
            int convId = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;

            // Carol n'est pas membre de la conversation Alice/Bob.
            ServiceResult<MessageDto> result =
                await _service.SendMessage(CarolId, Roles.User, convId, "intrusion");

            Assert.False(result.Success);
            Assert.Equal(0, await _db.Messages.CountAsync());
        }

        [Fact]
        public async Task Send_EmptyBody_Fails()
        {
            MakeFriends(AliceId, BobId);
            int convId = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;

            ServiceResult<MessageDto> result =
                await _service.SendMessage(AliceId, Roles.User, convId, "   ");

            Assert.False(result.Success);
        }

        [Fact]
        public async Task Send_RecipientOffline_PersistsNotification_AndBumpsUpdatedAt()
        {
            MakeFriends(AliceId, BobId);
            ConversationDto conv = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!;
            DateTime createdAt = (await _db.Conversations.SingleAsync()).UpdatedAt;

            _presence.SetOffline(BobId);

            ServiceResult<MessageDto> result =
                await _service.SendMessage(AliceId, Roles.User, conv.Id, "  hello bob  ");

            Assert.True(result.Success);
            Assert.Equal("hello bob", result.Data!.Body); // trim appliqué
            Assert.Equal(AliceId, result.Data.SenderId);

            // Notification persistée pour le destinataire hors-ligne.
            Assert.Single(_notifications.Created);
            (int userId, string type, string? link) = _notifications.Created[0];
            Assert.Equal(BobId, userId);
            Assert.Equal(NotificationTypes.NewMessage, type);
            Assert.Equal($"/messages/{conv.Id}", link);

            DateTime bumped = (await _db.Conversations.SingleAsync()).UpdatedAt;
            Assert.True(bumped >= createdAt);
        }

        [Fact]
        public async Task Send_RecipientOnline_DoesNotPersistNotification()
        {
            MakeFriends(AliceId, BobId);
            int convId = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;

            _presence.SetOnline(BobId);

            ServiceResult<MessageDto> result =
                await _service.SendMessage(AliceId, Roles.User, convId, "yo");

            Assert.True(result.Success);
            Assert.Empty(_notifications.Created);
        }

        // ----------------------------- List / membership -----------------------------

        [Fact]
        public async Task ListMessages_NonMember_Fails()
        {
            MakeFriends(AliceId, BobId);
            int convId = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;

            ServiceResult<PagedResult<MessageDto>> result =
                await _service.ListMessages(CarolId, convId, 30, 0);

            Assert.False(result.Success);
        }

        [Fact]
        public async Task ListMessages_Member_ReturnsRecentFirst()
        {
            MakeFriends(AliceId, BobId);
            int convId = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;

            await _service.SendMessage(AliceId, Roles.User, convId, "first");
            await _service.SendMessage(BobId, Roles.User, convId, "second");

            ServiceResult<PagedResult<MessageDto>> result =
                await _service.ListMessages(AliceId, convId, 30, 0);

            Assert.True(result.Success);
            Assert.Equal(2, result.Data!.Total);
            Assert.Equal("second", result.Data.Items[0].Body); // DESC
        }

        [Fact]
        public async Task ListConversations_OrderedByUpdatedAtDesc_WithUnreadAndPreview()
        {
            MakeFriends(AliceId, BobId);
            MakeFriends(AliceId, CarolId);

            int convBob = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;
            int convCarol = (await _service.GetOrCreateConversation(AliceId, CarolId)).Data!.Id;

            await _service.SendMessage(BobId, Roles.User, convBob, "from bob");
            await _service.SendMessage(CarolId, Roles.User, convCarol, "from carol"); // plus récent

            PagedResult<ConversationDto> page = await _service.ListConversations(AliceId, 20, 0);

            Assert.Equal(2, page.Total);
            Assert.Equal(convCarol, page.Items[0].Id); // activité la plus récente en tête
            ConversationDto bobConv = page.Items.Single(c => c.Id == convBob);
            Assert.Equal(BobId, bobConv.OtherUser.Id);
            Assert.Equal("from bob", bobConv.LastMessageBody);
            Assert.Equal("text", bobConv.LastMessageType);
            Assert.Equal(1, bobConv.UnreadCount); // message reçu non lu
        }

        // ----------------------------- Unread / MarkRead -----------------------------

        [Fact]
        public async Task CountUnread_OnlyReceivedUnread_AcrossConversations()
        {
            MakeFriends(AliceId, BobId);
            MakeFriends(AliceId, CarolId);
            int convBob = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;
            int convCarol = (await _service.GetOrCreateConversation(AliceId, CarolId)).Data!.Id;

            await _service.SendMessage(BobId, Roles.User, convBob, "hi");      // reçu par Alice
            await _service.SendMessage(CarolId, Roles.User, convCarol, "hey"); // reçu par Alice
            await _service.SendMessage(AliceId, Roles.User, convBob, "envoyé");// envoyé par Alice -> pas non-lu

            Assert.Equal(2, await _service.CountUnread(AliceId));
        }

        [Fact]
        public async Task MarkRead_NonMember_ReturnsNull()
        {
            MakeFriends(AliceId, BobId);
            int convId = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;

            int? marked = await _service.MarkConversationRead(CarolId, convId);
            Assert.Null(marked);
        }

        [Fact]
        public async Task MarkRead_MarksReceivedUnread_AndIsIdempotent()
        {
            MakeFriends(AliceId, BobId);
            int convId = (await _service.GetOrCreateConversation(AliceId, BobId)).Data!.Id;

            await _service.SendMessage(BobId, Roles.User, convId, "1");
            await _service.SendMessage(BobId, Roles.User, convId, "2");
            await _service.SendMessage(AliceId, Roles.User, convId, "self"); // ne compte pas

            int? first = await _service.MarkConversationRead(AliceId, convId);
            Assert.Equal(2, first);
            Assert.Equal(0, await _service.CountUnread(AliceId));

            int? second = await _service.MarkConversationRead(AliceId, convId);
            Assert.Equal(0, second); // rien de neuf à marquer
        }

        // ----------------------------- doubles -----------------------------

        private sealed class FakePresenceTracker : IPresenceTracker
        {
            private readonly HashSet<int> _online = new();
            public bool Connect(int userId) { _online.Add(userId); return true; }
            public bool Disconnect(int userId) { _online.Remove(userId); return true; }
            public bool IsOnline(int userId) => _online.Contains(userId);
            public void SetOnline(int userId) => _online.Add(userId);
            public void SetOffline(int userId) => _online.Remove(userId);
        }

        /// <summary>Laisse passer tous les envois : le burst anti-spam n'est pas l'objet de ces tests.</summary>
        private sealed class AllowAllRateLimiter : IRateLimiter
        {
            public bool IsAllowed(string key, int limit, TimeSpan window) => true;
        }

        /// <summary>Upload no-op : renvoie un chemin relatif déterministe sans toucher le disque.</summary>
        private sealed class NoOpFileUploadService : IFileUploadService
        {
            public Task<string> UploadAsync(IFormFile file, string targetFolder, string[] allowedExtensions, long maxSizeBytes, string? fileName = null)
                => Task.FromResult($"{targetFolder}/{fileName ?? Guid.NewGuid() + ".png"}".Replace("\\", "/"));
            public Task DeleteAsync(string relativePath) => Task.CompletedTask;
            public Task DeleteWithDerivativesAsync(string relativePath) => Task.CompletedTask;
            public Task<string?> MoveWithDerivativesAsync(string sourceRelative, string destFolder) =>
                Task.FromResult<string?>($"{destFolder.TrimEnd('/')}/{Path.GetFileName(sourceRelative)}");
        }

        private sealed class FakeWebHostEnvironment : IWebHostEnvironment
        {
            public string WebRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "messaging-tests-wwwroot");
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "Tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; } = Path.GetTempPath();
            public string EnvironmentName { get; set; } = "Test";
        }

        private sealed class RecordingNotificationService : INotificationService
        {
            public List<(int userId, string type, string? link)> Created { get; } = new();

            public Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null)
            {
                Created.Add((userId, type, link));
                return Task.CompletedTask;
            }

            public Task CreateAsync(int userId, string type, string message, string? link = null)
            {
                Created.Add((userId, type, link));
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

        private sealed class NoOpHubContext : IHubContext<NotificationHub>
        {
            public IHubClients Clients { get; } = new NoOpHubClients();
            public IGroupManager Groups { get; } = new NoOpGroupManager();

            private sealed class NoOpHubClients : IHubClients
            {
                private static readonly IClientProxy Proxy = new NoOpClientProxy();
                public IClientProxy All => Proxy;
                public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy;
                public IClientProxy Client(string connectionId) => Proxy;
                public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy;
                public IClientProxy Group(string groupName) => Proxy;
                public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Proxy;
                public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy;
                public IClientProxy User(string userId) => Proxy;
                public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy;
            }

            private sealed class NoOpClientProxy : IClientProxy
            {
                public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
                    => Task.CompletedTask;
            }

            private sealed class NoOpGroupManager : IGroupManager
            {
                public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
                    => Task.CompletedTask;
                public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
                    => Task.CompletedTask;
            }
        }
    }
}
