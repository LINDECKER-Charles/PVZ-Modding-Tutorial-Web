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
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace BoilerplateJWT.Tests.Messaging
{
    /// <summary>
    /// Complément de <see cref="MessagingServiceTests"/> : envoi d'images (gardes, upload invalide,
    /// succès avec URL gatée), throttle anti-burst, bornes du corps, résolution des médias
    /// (anti path-traversal, appartenance, schéma hérité et par utilisateur) et réécriture srcset.
    /// Utilise un wwwroot temporaire réel pour les chemins disque.
    /// </summary>
    public sealed class MessagingServiceMediaTests : IDisposable
    {
        private const int AliceId = 1;
        private const int BobId = 2;
        private const int CarolId = 3;

        private readonly AppDbContext _db;
        private readonly string _webRoot;
        private readonly TogglableRateLimiter _limiter = new();
        private readonly MessagingService _service;

        public MessagingServiceMediaTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"messaging-media-tests-{Guid.NewGuid()}")
                .Options;
            _db = new AppDbContext(options);

            _db.Users.AddRange(NewUser(AliceId, "alice"), NewUser(BobId, "bob"), NewUser(CarolId, "carol"));
            _db.SaveChanges();

            _webRoot = Path.Combine(Path.GetTempPath(), $"messaging-media-www-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_webRoot);

            IWebHostEnvironment env = new FakeEnv(_webRoot);
            NoOpPresenceTracker presence = new();
            MessageMediaService media = new(_db, new FileUploadService(env), env, new HttpContextAccessor());
            _service = new MessagingService(
                _db, new NoOpNotificationService(), presence, new NoOpHubContext(),
                _limiter, media, new MessagingProjections(_db, presence, media));
        }

        public void Dispose()
        {
            _db.Dispose();
            try { Directory.Delete(_webRoot, recursive: true); } catch { /* best-effort */ }
            GC.SuppressFinalize(this);
        }

        // ----------------------------- Texte : bornes et throttle -----------------------------

        [Fact]
        public async Task Send_BodyTooLong_Fails()
        {
            int convId = SeedConversation(AliceId, BobId);
            string body = new string('x', Message.MaxBodyLength + 1);

            ServiceResult<MessageDto> result = await _service.SendMessage(AliceId, Roles.User, convId, body);

            Assert.False(result.Success);
            Assert.Contains(Message.MaxBodyLength.ToString(), result.Message);
        }

        [Fact]
        public async Task Send_UnknownConversation_Fails()
        {
            ServiceResult<MessageDto> result = await _service.SendMessage(AliceId, Roles.User, 999, "x");
            Assert.False(result.Success);
        }

        [Fact]
        public async Task Send_RateLimited_FailsWithRateLimitedKind_AndPersistsNothing()
        {
            int convId = SeedConversation(AliceId, BobId);
            _limiter.Allow = false;

            ServiceResult<MessageDto> result = await _service.SendMessage(AliceId, Roles.User, convId, "spam");

            Assert.False(result.Success);
            Assert.Equal(ServiceErrorKind.RateLimited, result.ErrorKind);
            Assert.Equal(0, await _db.Messages.CountAsync());
        }

        [Fact]
        public async Task GetOrCreate_UnknownOtherUser_Fails()
        {
            ServiceResult<ConversationDto> result = await _service.GetOrCreateConversation(AliceId, 999);
            Assert.False(result.Success);
            Assert.Contains("introuvable", result.Message);
        }

        // ----------------------------- SendImageMessage -----------------------------

        [Fact]
        public async Task SendImage_Banned_Fails()
        {
            int convId = SeedConversation(AliceId, BobId);
            ServiceResult<MessageDto> result =
                await _service.SendImageMessage(AliceId, Roles.Banned, convId, PngFormFile());
            Assert.False(result.Success);
        }

        [Fact]
        public async Task SendImage_NoFile_Fails()
        {
            int convId = SeedConversation(AliceId, BobId);
            ServiceResult<MessageDto> result =
                await _service.SendImageMessage(AliceId, Roles.User, convId, null!);
            Assert.False(result.Success);
        }

        [Fact]
        public async Task SendImage_TooLarge_Fails()
        {
            int convId = SeedConversation(AliceId, BobId);
            IFormFile big = FormFileOf(new byte[1], "big.png", "image/png", lengthOverride: 11 * 1024 * 1024);

            ServiceResult<MessageDto> result = await _service.SendImageMessage(AliceId, Roles.User, convId, big);

            Assert.False(result.Success);
            Assert.Contains("10 Mo", result.Message);
        }

        [Fact]
        public async Task SendImage_NonMember_Fails()
        {
            int convId = SeedConversation(AliceId, BobId);
            ServiceResult<MessageDto> result =
                await _service.SendImageMessage(CarolId, Roles.User, convId, PngFormFile());
            Assert.False(result.Success);
        }

        [Fact]
        public async Task SendImage_RateLimited_Fails()
        {
            int convId = SeedConversation(AliceId, BobId);
            _limiter.Allow = false;

            ServiceResult<MessageDto> result =
                await _service.SendImageMessage(AliceId, Roles.User, convId, PngFormFile());

            Assert.False(result.Success);
            Assert.Equal(ServiceErrorKind.RateLimited, result.ErrorKind);
        }

        [Fact]
        public async Task SendImage_InvalidMagicNumber_FailsAsBusinessError()
        {
            int convId = SeedConversation(AliceId, BobId);
            IFormFile fake = FormFileOf(new byte[] { 1, 2, 3, 4 }, "fake.png", "image/png");

            ServiceResult<MessageDto> result = await _service.SendImageMessage(AliceId, Roles.User, convId, fake);

            Assert.False(result.Success);
            Assert.Equal(0, await _db.Messages.CountAsync());
        }

        [Fact]
        public async Task SendImage_Valid_PersistsImageMessage_WithGatedUrl()
        {
            int convId = SeedConversation(AliceId, BobId);

            ServiceResult<MessageDto> result =
                await _service.SendImageMessage(AliceId, Roles.User, convId, PngFormFile());

            Assert.True(result.Success, result.Message);
            Assert.Equal("image", result.Data!.Type);
            Assert.Equal(string.Empty, result.Data.Body);
            // URL gatée (jamais le chemin statique), schéma par utilisateur (feature 40).
            Assert.NotNull(result.Data.ImageUrl);
            Assert.Contains($"api/messages/media/{AliceId}/{convId}/", result.Data.ImageUrl);
            Assert.DoesNotContain("uploads/", result.Data.ImageUrl);

            Message stored = await _db.Messages.SingleAsync();
            Assert.Equal(MessageType.Image, stored.Type);
            Assert.StartsWith($"uploads/users/{AliceId}/messages/{convId}/", stored.ImageUrl);

            // Aperçu de conversation : type image, sans corps ni pictogramme (libellé localisé côté front).
            PagedResult<ConversationDto> page = await _service.ListConversations(BobId, 20, 0);
            Assert.Equal("image", page.Items[0].LastMessageType);
            Assert.Null(page.Items[0].LastMessageBody);
        }

        // ----------------------------- ListMessages : réécriture média / srcset -----------------------------

        [Fact]
        public async Task ListMessages_RewritesLegacyImagePathAndSrcset()
        {
            int convId = SeedConversation(AliceId, BobId);
            _db.Messages.Add(new Message
            {
                ConversationId = convId,
                SenderId = AliceId,
                Type = MessageType.Image,
                Body = string.Empty,
                ImageUrl = $"uploads/messages/{convId}/photo.png",
                Srcset = $"uploads/messages/{convId}/photo-480.png 480w, uploads/messages/{convId}/photo-960.png 960w",
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();

            ServiceResult<PagedResult<MessageDto>> result = await _service.ListMessages(AliceId, convId, 30, 0);

            Assert.True(result.Success);
            MessageDto dto = Assert.Single(result.Data!.Items);
            // Schéma hérité -> endpoint gaté hérité.
            Assert.Equal($"/api/messages/media/{convId}/photo.png", dto.ImageUrl);
            Assert.Equal(
                $"/api/messages/media/{convId}/photo-480.png 480w, /api/messages/media/{convId}/photo-960.png 960w",
                dto.Srcset);
        }

        // ----------------------------- ResolveMediaAsync -----------------------------

        [Fact]
        public async Task ResolveMedia_UserScoped_MemberAndExistingFile_Succeeds()
        {
            int convId = SeedConversation(AliceId, BobId);
            WriteWebRootFile($"uploads/users/{AliceId}/messages/{convId}/pic.png", MinimalPng());

            MessageMediaFile? file = await _service.ResolveMediaAsync(BobId, AliceId, convId, "pic.png");

            Assert.NotNull(file);
            Assert.Equal("image/png", file!.ContentType);
            Assert.True(File.Exists(file.PhysicalPath));
        }

        [Fact]
        public async Task ResolveMedia_UserScoped_InvalidArgs_ReturnsNull()
        {
            Assert.Null(await _service.ResolveMediaAsync(AliceId, 0, 1, "x.png"));
            Assert.Null(await _service.ResolveMediaAsync(AliceId, AliceId, 0, "x.png"));
            Assert.Null(await _service.ResolveMediaAsync(AliceId, AliceId, 1, "  "));
        }

        [Fact]
        public async Task ResolveMedia_UserScoped_NonMemberActorOrOwner_ReturnsNull()
        {
            int convId = SeedConversation(AliceId, BobId);
            WriteWebRootFile($"uploads/users/{AliceId}/messages/{convId}/pic.png", MinimalPng());

            // Carol (acteur) n'est pas membre.
            Assert.Null(await _service.ResolveMediaAsync(CarolId, AliceId, convId, "pic.png"));
            // Carol (propriétaire revendiqué) n'est pas membre non plus.
            Assert.Null(await _service.ResolveMediaAsync(AliceId, CarolId, convId, "pic.png"));
        }

        [Fact]
        public async Task ResolveMedia_Legacy_MemberAndExistingFile_Succeeds()
        {
            int convId = SeedConversation(AliceId, BobId);
            WriteWebRootFile($"uploads/messages/{convId}/old.png", MinimalPng());

            MessageMediaFile? file = await _service.ResolveMediaAsync(AliceId, convId, "old.png");

            Assert.NotNull(file);
            Assert.Equal("image/png", file!.ContentType);
        }

        [Fact]
        public async Task ResolveMedia_Legacy_NonMember_ReturnsNull()
        {
            int convId = SeedConversation(AliceId, BobId);
            WriteWebRootFile($"uploads/messages/{convId}/old.png", MinimalPng());

            Assert.Null(await _service.ResolveMediaAsync(CarolId, convId, "old.png"));
        }

        [Theory]
        [InlineData("../secret.png")]
        [InlineData("..\\secret.png")]
        [InlineData("sub/secret.png")]
        public async Task ResolveMedia_CompositeFileName_IsRejected(string fileName)
        {
            int convId = SeedConversation(AliceId, BobId);
            Assert.Null(await _service.ResolveMediaAsync(AliceId, convId, fileName));
        }

        [Fact]
        public async Task ResolveMedia_MissingFile_ReturnsNull()
        {
            int convId = SeedConversation(AliceId, BobId);
            Assert.Null(await _service.ResolveMediaAsync(AliceId, convId, "ghost.png"));
        }

        [Fact]
        public async Task ResolveMedia_UnknownExtension_FallsBackToOctetStream()
        {
            int convId = SeedConversation(AliceId, BobId);
            WriteWebRootFile($"uploads/messages/{convId}/blob.weird", new byte[] { 1 });

            MessageMediaFile? file = await _service.ResolveMediaAsync(AliceId, convId, "blob.weird");

            Assert.NotNull(file);
            Assert.Equal("application/octet-stream", file!.ContentType);
        }

        // ----------------------------- Helpers -----------------------------

        private int SeedConversation(int a, int b)
        {
            Conversation conv = new()
            {
                ParticipantAId = Math.Min(a, b),
                ParticipantBId = Math.Max(a, b),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.Conversations.Add(conv);
            _db.SaveChanges();
            return conv.Id;
        }

        private void WriteWebRootFile(string relative, byte[] content)
        {
            string full = Path.Combine(_webRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, content);
        }

        private static IFormFile PngFormFile() => FormFileOf(MinimalPng(), "photo.png", "image/png");

        private static IFormFile FormFileOf(byte[] content, string fileName, string contentType, long? lengthOverride = null)
        {
            var ms = new MemoryStream(content);
            return new FormFile(ms, 0, lengthOverride ?? content.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }

        /// <summary>PNG 1x1 valide (signature reconnue par FileUploadService).</summary>
        private static byte[] MinimalPng() => Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAAC0lEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

        private static User NewUser(int id, string slug) => new()
        {
            Id = id,
            Email = $"{slug}@test.local",
            Slug = slug,
            Username = slug,
            Password = "x",
            Role = Roles.User
        };

        // ----------------------------- doubles -----------------------------

        private sealed class TogglableRateLimiter : IRateLimiter
        {
            public bool Allow { get; set; } = true;
            public bool IsAllowed(string key, int limit, TimeSpan window) => Allow;
        }

        private sealed class NoOpPresenceTracker : IPresenceTracker
        {
            public bool Connect(int userId) => true;
            public bool Disconnect(int userId) => true;
            public bool IsOnline(int userId) => true; // en ligne : pas de notification persistée
        }

        private sealed class NoOpNotificationService : INotificationService
        {
            public Task CreateAsync(int userId, string type, string? link = null, IReadOnlyDictionary<string, string?>? metadata = null) => Task.CompletedTask;
            public Task CreateAsync(int userId, string type, string message, string? link = null) => Task.CompletedTask;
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
                public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
                public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
            }
        }

        private sealed class FakeEnv : IWebHostEnvironment
        {
            public FakeEnv(string webRoot)
            {
                WebRootPath = webRoot;
                ContentRootPath = webRoot;
            }

            public string WebRootPath { get; set; }
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; }
            public string EnvironmentName { get; set; } = "Development";
        }
    }
}
