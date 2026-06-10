using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Messaging;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BoilerplateJWT.Tests.Messaging
{
    /// <summary>
    /// Tests de <see cref="PresenceService"/> : diffusion <c>presence_changed</c> aux SEULS
    /// interlocuteurs (autre participant de chaque conversation), absence de diffusion quand
    /// l'utilisateur n'a aucune conversation, et payload correct (UserId / IsOnline).
    /// <para>
    /// La branche <c>OnUserOfflineAsync</c> utilise <c>ExecuteUpdateAsync</c>, non supporté par
    /// le provider InMemory (cf. memory ef-npgsql-translation-trap) ; on couvre donc le chemin
    /// online (résolution des pairs + broadcast), commun aux deux transitions de présence.
    /// </para>
    /// </summary>
    public sealed class PresenceServiceTests : IDisposable
    {
        private const int Alice = 1;
        private const int Bob = 2;
        private const int Carol = 3;

        private readonly ServiceProvider _provider;
        private readonly AppDbContext _db;
        private readonly RecordingHubContext _hub = new();
        private readonly PresenceService _service;

        public PresenceServiceTests()
        {
            string dbName = $"presence-tests-{Guid.NewGuid()}";
            ServiceCollection services = new();
            services.AddDbContext<AppDbContext>(o => o
                .UseInMemoryDatabase(dbName)
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
            _provider = services.BuildServiceProvider();

            _db = _provider.GetRequiredService<AppDbContext>();
            _db.Users.AddRange(NewUser(Alice, "alice"), NewUser(Bob, "bob"), NewUser(Carol, "carol"));
            _db.SaveChanges();

            IServiceScopeFactory factory = _provider.GetRequiredService<IServiceScopeFactory>();
            _service = new PresenceService(factory, _hub);
        }

        private static User NewUser(int id, string slug) => new()
        {
            Id = id, Email = $"{slug}@t", Slug = slug, Username = slug, Password = "x", Role = Roles.User
        };

        private void SeedConversation(int a, int b)
        {
            _db.Conversations.Add(new Conversation
            {
                ParticipantAId = Math.Min(a, b),
                ParticipantBId = Math.Max(a, b),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            _db.SaveChanges();
        }

        public void Dispose()
        {
            _db.Dispose();
            _provider.Dispose();
            GC.SuppressFinalize(this);
        }

        [Fact]
        public async Task OnUserOnline_NoConversations_DoesNotBroadcast()
        {
            await _service.OnUserOnlineAsync(Alice);
            Assert.Empty(_hub.Sends);
        }

        [Fact]
        public async Task OnUserOnline_BroadcastsToPeers_WithOnlinePayload()
        {
            SeedConversation(Alice, Bob);
            SeedConversation(Alice, Carol);

            await _service.OnUserOnlineAsync(Alice);

            (IReadOnlyList<string> targets, string evt, object? payload) = Assert.Single(_hub.Sends);
            Assert.Equal("presence_changed", evt);
            // Pairs = Bob et Carol (autre participant de chaque conversation).
            Assert.Equal(new[] { Bob.ToString(), Carol.ToString() }.OrderBy(x => x), targets.OrderBy(x => x));

            // Payload anonyme { UserId, IsOnline, LastSeenAt }.
            Assert.Equal(Alice, GetProp<int>(payload!, "UserId"));
            Assert.True(GetProp<bool>(payload!, "IsOnline"));
            Assert.Null(GetProp<DateTime?>(payload!, "LastSeenAt"));
        }

        private static T GetProp<T>(object obj, string name) =>
            (T)obj.GetType().GetProperty(name)!.GetValue(obj)!;

        // ---- recording hub ----

        private sealed class RecordingHubContext : IHubContext<NotificationHub>
        {
            public List<(IReadOnlyList<string> targets, string method, object? payload)> Sends { get; } = new();
            public IHubClients Clients { get; }
            public IGroupManager Groups { get; } = new NoOpGroupManager();

            public RecordingHubContext() => Clients = new RecordingClients(this);

            private sealed class RecordingClients : IHubClients
            {
                private readonly RecordingHubContext _ctx;
                public RecordingClients(RecordingHubContext ctx) => _ctx = ctx;

                public IClientProxy Users(IReadOnlyList<string> userIds) => new RecordingProxy(_ctx, userIds);

                public IClientProxy All => new RecordingProxy(_ctx, Array.Empty<string>());
                public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => All;
                public IClientProxy Client(string connectionId) => All;
                public IClientProxy Clients(IReadOnlyList<string> connectionIds) => All;
                public IClientProxy Group(string groupName) => All;
                public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => All;
                public IClientProxy Groups(IReadOnlyList<string> groupNames) => All;
                public IClientProxy User(string userId) => All;
            }

            private sealed class RecordingProxy : IClientProxy
            {
                private readonly RecordingHubContext _ctx;
                private readonly IReadOnlyList<string> _targets;
                public RecordingProxy(RecordingHubContext ctx, IReadOnlyList<string> targets)
                {
                    _ctx = ctx;
                    _targets = targets;
                }

                public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
                {
                    _ctx.Sends.Add((_targets, method, args.FirstOrDefault()));
                    return Task.CompletedTask;
                }
            }

            private sealed class NoOpGroupManager : IGroupManager
            {
                public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
                public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
            }
        }
    }
}
