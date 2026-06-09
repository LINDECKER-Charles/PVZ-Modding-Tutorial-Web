using BoilerplateJWT.API_Layer.Hubs.Core;
using Xunit;

namespace BoilerplateJWT.Tests.Notifications
{
    /// <summary>
    /// Couvre <see cref="PresenceTracker"/> : comptage in-memory des connexions
    /// simultanées (multi-onglets), transitions 1re connexion / dernière déconnexion,
    /// idempotence sous concurrence.
    /// </summary>
    public sealed class PresenceTrackerTests
    {
        [Fact]
        public void Connect_FirstTime_ReturnsTrueThenFalse()
        {
            PresenceTracker tracker = new();

            Assert.True(tracker.Connect(1));   // 1re connexion
            Assert.False(tracker.Connect(1));  // onglet additionnel
            Assert.True(tracker.IsOnline(1));
        }

        [Fact]
        public void Disconnect_LastConnection_ReturnsTrueAndGoesOffline()
        {
            PresenceTracker tracker = new();
            tracker.Connect(1);
            tracker.Connect(1);

            Assert.False(tracker.Disconnect(1)); // reste 1 connexion
            Assert.True(tracker.IsOnline(1));
            Assert.True(tracker.Disconnect(1));  // dernière
            Assert.False(tracker.IsOnline(1));
        }

        [Fact]
        public void Disconnect_UnknownUser_ReturnsTrue()
        {
            PresenceTracker tracker = new();
            Assert.True(tracker.Disconnect(999));
        }

        [Fact]
        public void IsOnline_DistinctUsers_AreIndependent()
        {
            PresenceTracker tracker = new();
            tracker.Connect(1);

            Assert.True(tracker.IsOnline(1));
            Assert.False(tracker.IsOnline(2));
        }

        [Fact]
        public void ConnectDisconnect_Concurrent_BalancesToOffline()
        {
            PresenceTracker tracker = new();
            const int n = 500;

            Parallel.For(0, n, _ => tracker.Connect(42));
            Parallel.For(0, n, _ => tracker.Disconnect(42));

            Assert.False(tracker.IsOnline(42));
        }

        [Fact]
        public void ConnectThenDisconnectAll_AllowsReConnectTransition()
        {
            PresenceTracker tracker = new();

            Assert.True(tracker.Connect(7));
            Assert.True(tracker.Disconnect(7));
            // Après être repassé hors-ligne, une nouvelle connexion redevient une 1re transition.
            Assert.True(tracker.Connect(7));
        }
    }
}
