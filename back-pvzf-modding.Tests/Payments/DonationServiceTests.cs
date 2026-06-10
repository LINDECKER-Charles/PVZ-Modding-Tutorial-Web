using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Payments;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Payments;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Payments;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BoilerplateJWT.Tests.Payments
{
    /// <summary>
    /// Tests de <see cref="DonationService"/> sur EF InMemory : liste paginée des dons d'un
    /// utilisateur (tri date desc, normalisation limit/offset, flag abonnement actif) et statut
    /// supporter (introuvable vs sans SupporterSince vs supporter avec durée).
    /// </summary>
    public sealed class DonationServiceTests : IDisposable
    {
        private const int UserId = 1;

        private readonly AppDbContext _db;
        private readonly DonationService _service;

        public DonationServiceTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"donations-tests-{Guid.NewGuid()}")
                .Options;

            _db = new AppDbContext(options);
            _db.Users.Add(new User { Id = UserId, Email = "u@t", Slug = "u", Username = "u", Password = "x", Role = Roles.User });
            _db.SaveChanges();

            _service = new DonationService(_db);
        }

        public void Dispose()
        {
            _db.Dispose();
            GC.SuppressFinalize(this);
        }

        private Donation SeedDonation(
            DonationType type, DonationStatus status, DateTime createdAt,
            string? subscriptionId = null, int? userId = UserId)
        {
            Donation d = new()
            {
                UserId = userId,
                Email = "u@t",
                AmountCents = 500,
                Currency = "EUR",
                Type = type,
                StripeSessionId = Guid.NewGuid().ToString(),
                StripeSubscriptionId = subscriptionId,
                Status = status,
                CreatedAt = createdAt
            };
            _db.Donations.Add(d);
            _db.SaveChanges();
            return d;
        }

        [Fact]
        public async Task GetMyDonations_OrdersByCreatedAtDesc()
        {
            SeedDonation(DonationType.Oneshot, DonationStatus.Completed, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            SeedDonation(DonationType.Oneshot, DonationStatus.Pending, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));

            PagedResult<DonationSummary> page = await _service.GetMyDonationsAsync(UserId, 50, 0);

            Assert.Equal(2, page.Total);
            Assert.Equal(DonationStatus.Pending, page.Items[0].Status); // plus récent d'abord
        }

        [Fact]
        public async Task GetMyDonations_OnlyOwnDonations()
        {
            SeedDonation(DonationType.Oneshot, DonationStatus.Completed, DateTime.UtcNow, userId: UserId);
            SeedDonation(DonationType.Oneshot, DonationStatus.Completed, DateTime.UtcNow, userId: 999);

            PagedResult<DonationSummary> page = await _service.GetMyDonationsAsync(UserId, 50, 0);
            Assert.Equal(1, page.Total);
        }

        [Fact]
        public async Task GetMyDonations_NormalizesLimitAndOffset()
        {
            for (int i = 0; i < 3; i++)
                SeedDonation(DonationType.Oneshot, DonationStatus.Completed, DateTime.UtcNow.AddSeconds(i));

            // limit <= 0 -> 100 (cap) ; offset < 0 -> 0.
            PagedResult<DonationSummary> page = await _service.GetMyDonationsAsync(UserId, -5, -10);
            Assert.Equal(100, page.Limit);
            Assert.Equal(0, page.Offset);
            Assert.Equal(3, page.Items.Count);
        }

        [Fact]
        public async Task GetMyDonations_HasActiveSubscription_OnlyWhenCompletedWithSubId()
        {
            SeedDonation(DonationType.SubscriptionMonthly, DonationStatus.Completed, DateTime.UtcNow.AddSeconds(2), subscriptionId: "sub_1");
            SeedDonation(DonationType.SubscriptionMonthly, DonationStatus.Cancelled, DateTime.UtcNow.AddSeconds(1), subscriptionId: "sub_2");
            SeedDonation(DonationType.Oneshot, DonationStatus.Completed, DateTime.UtcNow, subscriptionId: null);

            PagedResult<DonationSummary> page = await _service.GetMyDonationsAsync(UserId, 50, 0);

            Assert.True(page.Items.Single(d => d.Type == DonationType.SubscriptionMonthly && d.Status == DonationStatus.Completed).HasActiveSubscription);
            Assert.False(page.Items.Single(d => d.Status == DonationStatus.Cancelled).HasActiveSubscription);
            Assert.False(page.Items.Single(d => d.Type == DonationType.Oneshot).HasActiveSubscription);
        }

        [Fact]
        public async Task SupporterStatus_UnknownUser_ReturnsNull()
        {
            Assert.Null(await _service.GetSupporterStatusAsync(999));
        }

        [Fact]
        public async Task SupporterStatus_NotSupporter_ReturnsFalseNoDuration()
        {
            SupporterStatusResponse? status = await _service.GetSupporterStatusAsync(UserId);

            Assert.NotNull(status);
            Assert.False(status!.IsSupporter);
            Assert.Null(status.Since);
            Assert.Null(status.DurationDays);
        }

        [Fact]
        public async Task SupporterStatus_Supporter_ReturnsSinceAndDuration()
        {
            User user = await _db.Users.SingleAsync(u => u.Id == UserId);
            user.SupporterSince = DateTime.UtcNow.AddDays(-10);
            await _db.SaveChangesAsync();

            SupporterStatusResponse? status = await _service.GetSupporterStatusAsync(UserId);

            Assert.NotNull(status);
            Assert.True(status!.IsSupporter);
            Assert.NotNull(status.Since);
            Assert.True(status.DurationDays >= 9);
        }
    }
}
