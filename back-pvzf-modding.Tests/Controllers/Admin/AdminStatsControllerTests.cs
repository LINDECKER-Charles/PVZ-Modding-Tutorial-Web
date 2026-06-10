using BoilerplateJWT.API_Layer.Controllers.Admin;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Stats;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Admin
{
    /// <summary>
    /// Tests directs de <see cref="AdminStatsController"/> (feature 35) : relais des agrégats du
    /// service, validation de la borne <c>days</c> [1..90] (hors borne -&gt; ProblemDetails 400)
    /// et composition du payload trafic (méthodes + top endpoints).
    /// </summary>
    public class AdminStatsControllerTests
    {
        private sealed class StubAdminStatsService : IAdminStatsService
        {
            public AdminOverviewStats Overview { get; } =
                new(10, 2, 5, 50, 1, 10, 0, 1, 2, 3, 4, 5, 6, 7.5);

            public IReadOnlyList<DailyCount> Signups { get; } =
                new[] { new DailyCount(new DateOnly(2026, 6, 1), 3) };

            public IReadOnlyList<ContentPoint> Content { get; } =
                new[] { new ContentPoint(new DateOnly(2026, 6, 1), 2, 4) };

            public IReadOnlyList<ReportsPoint> Reports { get; } =
                new[] { new ReportsPoint(new DateOnly(2026, 6, 1), 1, 1) };

            public AdminDistributions Distributions { get; } = new(
                new[] { new DistributionSlice("user", 8) },
                new[] { new DistributionSlice("active", 9) },
                new[] { new DistributionSlice("fr", 6) });

            public IReadOnlyList<MethodCount> Methods { get; } =
                new[] { new MethodCount("POST", 12) };

            public IReadOnlyList<EndpointHit> TopEndpoints { get; } =
                new[] { new EndpointHit("POST", "/api/topics", 5) };

            public int? LastSignupsDays;
            public int? LastTopCount;

            public Task<AdminOverviewStats> GetOverviewAsync(CancellationToken ct = default) =>
                Task.FromResult(Overview);

            public Task<IReadOnlyList<DailyCount>> GetSignupsAsync(int days = 30, CancellationToken ct = default)
            {
                LastSignupsDays = days;
                return Task.FromResult(Signups);
            }

            public Task<IReadOnlyList<ContentPoint>> GetContentTrendAsync(int days = 14, CancellationToken ct = default) =>
                Task.FromResult(Content);

            public Task<IReadOnlyList<ReportsPoint>> GetReportsTrendAsync(int days = 14, CancellationToken ct = default) =>
                Task.FromResult(Reports);

            public Task<AdminDistributions> GetDistributionsAsync(CancellationToken ct = default) =>
                Task.FromResult(Distributions);

            public Task<IReadOnlyList<MethodCount>> GetTrafficByMethodAsync(int days = 30, CancellationToken ct = default) =>
                Task.FromResult(Methods);

            public Task<IReadOnlyList<EndpointHit>> GetTopEndpointsAsync(int days = 30, int top = 7, CancellationToken ct = default)
            {
                LastTopCount = top;
                return Task.FromResult(TopEndpoints);
            }
        }

        private static (AdminStatsController controller, StubAdminStatsService stats) Make()
        {
            StubAdminStatsService stats = new();
            AdminStatsController controller = new(stats);
            controller.WithUser(ControllerTestHelpers.MakePrincipal(1, Roles.Admin));
            return (controller, stats);
        }

        private static void AssertInvalidDays(IActionResult result)
        {
            ObjectResult obj = Assert.IsType<ObjectResult>(result);
            Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
            ProblemDetails problem = Assert.IsType<ProblemDetails>(obj.Value);
            Assert.Equal("Paramètre invalide", problem.Title);
        }

        [Fact]
        public async Task Overview_ReturnsOkWithStats()
        {
            (AdminStatsController controller, StubAdminStatsService stats) = Make();
            var payload = ControllerTestHelpers.OkValue<AdminOverviewStats>(await controller.Overview(default));
            Assert.Same(stats.Overview, payload);
        }

        [Fact]
        public async Task Signups_ValidDays_ReturnsOk_AndForwardsDays()
        {
            (AdminStatsController controller, StubAdminStatsService stats) = Make();
            IActionResult result = await controller.Signups(7);

            Assert.IsType<OkObjectResult>(result);
            Assert.Equal(7, stats.LastSignupsDays);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(91)]
        public async Task Signups_DaysOutOfRange_ReturnsProblem400(int days)
        {
            (AdminStatsController controller, _) = Make();
            AssertInvalidDays(await controller.Signups(days));
        }

        [Fact]
        public async Task Content_ValidDays_ReturnsOk()
        {
            (AdminStatsController controller, _) = Make();
            Assert.IsType<OkObjectResult>(await controller.Content(14));
        }

        [Fact]
        public async Task Content_DaysOutOfRange_ReturnsProblem400()
        {
            (AdminStatsController controller, _) = Make();
            AssertInvalidDays(await controller.Content(0));
        }

        [Fact]
        public async Task Reports_ValidDays_ReturnsOk()
        {
            (AdminStatsController controller, _) = Make();
            Assert.IsType<OkObjectResult>(await controller.Reports(90)); // borne haute incluse
        }

        [Fact]
        public async Task Reports_DaysOutOfRange_ReturnsProblem400()
        {
            (AdminStatsController controller, _) = Make();
            AssertInvalidDays(await controller.Reports(120));
        }

        [Fact]
        public async Task Distributions_ReturnsOk()
        {
            (AdminStatsController controller, StubAdminStatsService stats) = Make();
            var payload = ControllerTestHelpers.OkValue<AdminDistributions>(await controller.Distributions(default));
            Assert.Same(stats.Distributions, payload);
        }

        [Fact]
        public async Task Traffic_ValidDays_CombinesMethodsAndTopEndpoints()
        {
            (AdminStatsController controller, StubAdminStatsService stats) = Make();
            IActionResult result = await controller.Traffic(30);

            AdminTraffic traffic = ControllerTestHelpers.OkValue<AdminTraffic>(result);
            Assert.Same(stats.Methods, traffic.Methods);
            Assert.Same(stats.TopEndpoints, traffic.TopEndpoints);
            Assert.Equal(7, stats.LastTopCount); // top fixé à 7 par le controller
        }

        [Fact]
        public async Task Traffic_DaysOutOfRange_ReturnsProblem400()
        {
            (AdminStatsController controller, _) = Make();
            AssertInvalidDays(await controller.Traffic(0));
        }
    }
}
