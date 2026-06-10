using System.Security.Claims;
using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.API_Layer.Hubs.Core;
using BoilerplateJWT.Infrastructure.Services.Application.Messaging;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BoilerplateJWT.Tests.Notifications
{
    /// <summary>
    /// Couvre <see cref="NotificationHub"/> : sur les TRANSITIONS de présence (1re connexion /
    /// dernière déconnexion) il délègue au <see cref="IPresenceService"/> ; sur un onglet
    /// additionnel ou une déconnexion non terminale il ne délègue pas. Résilience : un échec
    /// du service ne fait pas échouer (dé)connexion.
    /// </summary>
    public sealed class NotificationHubTests
    {
        private static NotificationHub MakeHub(IPresenceTracker tracker, RecordingPresenceService svc, int? userId)
        {
            return new NotificationHub(tracker, svc, NullLogger<NotificationHub>.Instance)
            {
                Context = new FakeHubCallerContext(userId)
            };
        }

        [Fact]
        public async Task OnConnected_FirstConnection_CallsOnUserOnline()
        {
            PresenceTracker tracker = new();
            RecordingPresenceService svc = new();
            NotificationHub hub = MakeHub(tracker, svc, 5);

            await hub.OnConnectedAsync();

            Assert.Equal(new[] { 5 }, svc.OnlineCalls);
            Assert.Empty(svc.OfflineCalls);
        }

        [Fact]
        public async Task OnConnected_AdditionalTab_DoesNotCallOnUserOnline()
        {
            PresenceTracker tracker = new();
            RecordingPresenceService svc = new();
            tracker.Connect(5); // déjà connecté

            await MakeHub(tracker, svc, 5).OnConnectedAsync();

            Assert.Empty(svc.OnlineCalls);
        }

        [Fact]
        public async Task OnConnected_NoUserId_DoesNothing()
        {
            RecordingPresenceService svc = new();
            await MakeHub(new PresenceTracker(), svc, null).OnConnectedAsync();
            Assert.Empty(svc.OnlineCalls);
        }

        [Fact]
        public async Task OnDisconnected_LastConnection_CallsOnUserOffline()
        {
            PresenceTracker tracker = new();
            RecordingPresenceService svc = new();
            tracker.Connect(5);

            await MakeHub(tracker, svc, 5).OnDisconnectedAsync(null);

            Assert.Equal(new[] { 5 }, svc.OfflineCalls);
        }

        [Fact]
        public async Task OnDisconnected_RemainingTab_DoesNotCallOnUserOffline()
        {
            PresenceTracker tracker = new();
            RecordingPresenceService svc = new();
            tracker.Connect(5);
            tracker.Connect(5);

            await MakeHub(tracker, svc, 5).OnDisconnectedAsync(null);

            Assert.Empty(svc.OfflineCalls);
        }

        [Fact]
        public async Task OnConnected_ServiceThrows_DoesNotPropagate()
        {
            RecordingPresenceService svc = new() { Throw = true };
            // Ne doit pas lever.
            await MakeHub(new PresenceTracker(), svc, 5).OnConnectedAsync();
            Assert.Single(svc.OnlineCalls);
        }

        [Fact]
        public async Task OnDisconnected_ServiceThrows_DoesNotPropagate()
        {
            PresenceTracker tracker = new();
            tracker.Connect(5);
            RecordingPresenceService svc = new() { Throw = true };

            await MakeHub(tracker, svc, 5).OnDisconnectedAsync(new Exception("boom"));
            Assert.Single(svc.OfflineCalls);
        }

        // ----------------------------- Doubles -----------------------------

        private sealed class RecordingPresenceService : IPresenceService
        {
            public List<int> OnlineCalls { get; } = new();
            public List<int> OfflineCalls { get; } = new();
            public bool Throw { get; init; }

            public Task OnUserOnlineAsync(int userId)
            {
                OnlineCalls.Add(userId);
                if (Throw) throw new InvalidOperationException("broadcast failed");
                return Task.CompletedTask;
            }

            public Task OnUserOfflineAsync(int userId)
            {
                OfflineCalls.Add(userId);
                if (Throw) throw new InvalidOperationException("broadcast failed");
                return Task.CompletedTask;
            }
        }

        private sealed class FakeHubCallerContext : HubCallerContext
        {
            private readonly ClaimsPrincipal _user;

            public FakeHubCallerContext(int? userId)
            {
                List<Claim> claims = new();
                if (userId.HasValue)
                    claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));
                _user = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
            }

            public override string ConnectionId => "conn-1";
            public override string? UserIdentifier => null;
            public override ClaimsPrincipal? User => _user;
            public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
            public override IFeatureCollection Features { get; } = new FeatureCollection();
            public override CancellationToken ConnectionAborted => CancellationToken.None;
            public override void Abort() { }
        }
    }
}
