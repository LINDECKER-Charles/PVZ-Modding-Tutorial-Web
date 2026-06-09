using System.Text.Json;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Notifications
{
    public class NotificationServiceTests : IDisposable
    {
        private const int AliceId = 1;
        private const int BobId = 2;

        private readonly AppDbContext _db;
        private readonly NotificationService _service;

        public NotificationServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"notif-tests-{Guid.NewGuid()}")
                .Options;

            _db = new AppDbContext(options);
            SeedUsers();
            _service = new NotificationService(_db, new NoOpHubContext());
        }

        private void SeedUsers()
        {
            _db.Users.AddRange(
                NewUser(AliceId, "alice"),
                NewUser(BobId, "bob"));
            _db.SaveChanges();
        }

        private static User NewUser(int id, string slug) => new()
        {
            Id = id,
            Email = $"{slug}@test.local",
            Slug = slug,
            Username = slug,
            Password = "x"
        };

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        [Fact]
        public async Task CreateAsync_WithMetadata_SerializesJsonAndDerivesFallbackMessage()
        {
            var metadata = new Dictionary<string, string?>
            {
                ["actorName"] = "Bob",
                ["topicTitle"] = "Mon topic"
            };

            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment, "/topics/x", metadata);

            Notification persisted = await _db.Notifications.SingleAsync();
            Assert.Equal(AliceId, persisted.UserId);
            Assert.Equal(NotificationTypes.TopicComment, persisted.Type);
            Assert.Equal("New comment on your topic", persisted.Message); // fallback EN neutre
            Assert.Equal("/topics/x", persisted.Link);
            Assert.False(persisted.IsRead);

            Assert.NotNull(persisted.MetadataJson);
            Dictionary<string, string?>? roundTrip =
                JsonSerializer.Deserialize<Dictionary<string, string?>>(persisted.MetadataJson!);
            Assert.NotNull(roundTrip);
            Assert.Equal("Bob", roundTrip!["actorName"]);
            Assert.Equal("Mon topic", roundTrip["topicTitle"]);
        }

        [Fact]
        public async Task CreateAsync_WithoutMetadata_LeavesMetadataJsonNull()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.FriendRequest);

            Notification persisted = await _db.Notifications.SingleAsync();
            Assert.Null(persisted.MetadataJson);
            Assert.Equal("You received a friend request", persisted.Message);
        }

        [Fact]
        public async Task ListForUser_ReturnsOnlyOwnNotifications_OrderedRecentFirst()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            await _service.CreateAsync(AliceId, NotificationTypes.FriendRequest);
            await _service.CreateAsync(BobId, NotificationTypes.TopicVote);

            PagedResult<NotificationDto> page = await _service.ListForUser(AliceId, 20, 0);

            Assert.Equal(2, page.Total);
            Assert.Equal(2, page.Items.Count);
            Assert.All(page.Items, dto => Assert.NotEqual(NotificationTypes.TopicVote, dto.Type));
            // Tri CreatedAt desc : la dernière créée (friend_request) en tête.
            Assert.Equal(NotificationTypes.FriendRequest, page.Items[0].Type);
        }

        [Fact]
        public async Task ListForUser_RespectsPaging()
        {
            for (int i = 0; i < 5; i++)
                await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);

            PagedResult<NotificationDto> page = await _service.ListForUser(AliceId, 2, 2);

            Assert.Equal(5, page.Total);
            Assert.Equal(2, page.Items.Count);
            Assert.Equal(2, page.Limit);
            Assert.Equal(2, page.Offset);
        }

        [Fact]
        public async Task CountUnread_CountsOnlyOwnUnread()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            await _service.CreateAsync(AliceId, NotificationTypes.FriendRequest);
            await _service.CreateAsync(BobId, NotificationTypes.TopicVote);

            int aliceFirst = (await _db.Notifications.Where(n => n.UserId == AliceId).OrderBy(n => n.Id).FirstAsync()).Id;
            await _service.MarkRead(AliceId, aliceFirst);

            Assert.Equal(1, await _service.CountUnread(AliceId));
            Assert.Equal(1, await _service.CountUnread(BobId));
        }

        [Fact]
        public async Task MarkRead_OwnNotification_MarksReadAndReturnsTrue()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            int id = (await _db.Notifications.SingleAsync()).Id;

            bool result = await _service.MarkRead(AliceId, id);

            Assert.True(result);
            Assert.True((await _db.Notifications.SingleAsync()).IsRead);
        }

        [Fact]
        public async Task MarkRead_NotOwner_DoesNotMarkAndReturnsFalse()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            int id = (await _db.Notifications.SingleAsync()).Id;

            bool result = await _service.MarkRead(BobId, id);

            Assert.False(result);
            Assert.False((await _db.Notifications.SingleAsync()).IsRead); // intact pour son propriétaire
        }

        [Fact]
        public async Task MarkRead_UnknownId_ReturnsFalse()
        {
            bool result = await _service.MarkRead(AliceId, 99999);
            Assert.False(result);
        }

        [Fact]
        public async Task MarkAllRead_OnlyAffectsOwnNotifications()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            await _service.CreateAsync(AliceId, NotificationTypes.FriendRequest);
            await _service.CreateAsync(BobId, NotificationTypes.TopicVote);

            await _service.MarkAllRead(AliceId);

            Assert.Equal(0, await _service.CountUnread(AliceId));
            Assert.Equal(1, await _service.CountUnread(BobId)); // non touché
        }

        [Fact]
        public async Task CreateAsync_MessageOverload_PersistsExplicitMessage()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.NewMessage, "Bob t'a écrit", "/messages/2");

            Notification persisted = await _db.Notifications.SingleAsync();
            Assert.Equal("Bob t'a écrit", persisted.Message);
            Assert.Equal("/messages/2", persisted.Link);
            Assert.Null(persisted.MetadataJson);
        }

        [Fact]
        public async Task CreateAsync_EmptyMetadata_LeavesMetadataJsonNull()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicVote, link: null,
                metadata: new Dictionary<string, string?>());

            Notification persisted = await _db.Notifications.SingleAsync();
            Assert.Null(persisted.MetadataJson);
            Assert.Equal("Someone upvoted your topic", persisted.Message);
        }

        [Theory]
        [InlineData(NotificationTypes.CommentReply, "Someone replied to your comment")]
        [InlineData(NotificationTypes.FriendAccept, "Your friend request was accepted")]
        [InlineData(NotificationTypes.NewMessage, "You have a new message")]
        [InlineData(NotificationTypes.ContentHidden, "Your content was hidden by a moderator")]
        [InlineData(NotificationTypes.AccountFrozen, "Your account has been frozen")]
        [InlineData(NotificationTypes.AccountUnfrozen, "Your account has been unfrozen")]
        [InlineData("unknown_type", "You have a new notification")]
        public async Task CreateAsync_FallbackMessage_PerType(string type, string expected)
        {
            await _service.CreateAsync(AliceId, type);

            Notification persisted = await _db.Notifications.SingleAsync();
            Assert.Equal(expected, persisted.Message);
        }

        [Fact]
        public async Task CreateAsync_PushesRealtimePayload()
        {
            RecordingHub hub = new();
            NotificationService svc = new(_db, hub);

            await svc.CreateAsync(AliceId, NotificationTypes.TopicComment, link: "/topics/x");

            Assert.Equal(AliceId.ToString(), hub.LastUser);
            Assert.Equal("notification_received", hub.LastMethod);
            Assert.NotNull(hub.LastPayload);
        }

        [Fact]
        public async Task MarkAsReadAsync_AliasOfMarkRead()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            int id = (await _db.Notifications.SingleAsync()).Id;

            await _service.MarkAsReadAsync(AliceId, id);

            Assert.True((await _db.Notifications.SingleAsync()).IsRead);
        }

        [Fact]
        public async Task MarkAllAsReadAsync_AliasOfMarkAllRead()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            await _service.CreateAsync(AliceId, NotificationTypes.FriendRequest);

            await _service.MarkAllAsReadAsync(AliceId);

            Assert.Equal(0, await _service.CountUnread(AliceId));
        }

        [Fact]
        public async Task MarkAllRead_NoUnread_NoOp()
        {
            // Aucune notif : la branche "count == 0" court-circuite sans SaveChanges.
            await _service.MarkAllRead(AliceId);
            Assert.Equal(0, await _service.CountUnread(AliceId));
        }

        [Fact]
        public async Task ClearAllAsync_RemovesOnlyOwnNotifications()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            await _service.CreateAsync(AliceId, NotificationTypes.FriendRequest);
            await _service.CreateAsync(BobId, NotificationTypes.TopicVote);

            await _service.ClearAllAsync(AliceId);

            Assert.Empty(await _db.Notifications.Where(n => n.UserId == AliceId).ToListAsync());
            Assert.Single(await _db.Notifications.Where(n => n.UserId == BobId).ToListAsync());
        }

        [Fact]
        public async Task GetUserNotifications_ReturnsOwnOrderedRecentFirst()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);
            await _service.CreateAsync(AliceId, NotificationTypes.FriendRequest);
            await _service.CreateAsync(BobId, NotificationTypes.TopicVote);

            List<Notification> list = await _service.GetUserNotifications(AliceId);

            Assert.Equal(2, list.Count);
            Assert.All(list, n => Assert.Equal(AliceId, n.UserId));
            Assert.Equal(NotificationTypes.FriendRequest, list[0].Type);
        }

        [Fact]
        public async Task ListForUser_DefaultsLimitAndClampsNegativeOffset()
        {
            await _service.CreateAsync(AliceId, NotificationTypes.TopicComment);

            PagedResult<NotificationDto> page = await _service.ListForUser(AliceId, 0, -3);

            Assert.Equal(20, page.Limit);
            Assert.Equal(0, page.Offset);
        }

        /// <summary>Hub enregistreur : capture la cible et le payload du push temps réel.</summary>
        private sealed class RecordingHub : IHubContext<NotificationHub>
        {
            public string? LastUser { get; private set; }
            public string? LastMethod { get; private set; }
            public object? LastPayload { get; private set; }

            public IHubClients Clients { get; }
            public IGroupManager Groups { get; } = new NoOpGroups();

            public RecordingHub() => Clients = new RecClients(this);

            private sealed class RecClients : IHubClients
            {
                private readonly RecordingHub _h;
                public RecClients(RecordingHub h) => _h = h;
                public IClientProxy User(string userId) { _h.LastUser = userId; return new RecProxy(_h); }
                public IClientProxy All => new RecProxy(_h);
                public IClientProxy AllExcept(IReadOnlyList<string> e) => All;
                public IClientProxy Client(string c) => All;
                public IClientProxy Clients(IReadOnlyList<string> c) => All;
                public IClientProxy Group(string g) => All;
                public IClientProxy GroupExcept(string g, IReadOnlyList<string> e) => All;
                public IClientProxy Groups(IReadOnlyList<string> g) => All;
                public IClientProxy Users(IReadOnlyList<string> u) => All;
            }

            private sealed class RecProxy : IClientProxy
            {
                private readonly RecordingHub _h;
                public RecProxy(RecordingHub h) => _h = h;
                public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
                {
                    _h.LastMethod = method;
                    _h.LastPayload = args.FirstOrDefault();
                    return Task.CompletedTask;
                }
            }

            private sealed class NoOpGroups : IGroupManager
            {
                public Task AddToGroupAsync(string c, string g, CancellationToken ct = default) => Task.CompletedTask;
                public Task RemoveFromGroupAsync(string c, string g, CancellationToken ct = default) => Task.CompletedTask;
            }
        }

        /// <summary>
        /// Stub no-op d'<see cref="IHubContext{NotificationHub}"/> : les tests valident la
        /// persistance/lecture, pas le transport temps réel. Le push SignalR est avalé.
        /// </summary>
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
