using BoilerplateJWT.API_Layer.Controllers.Seo;
using BoilerplateJWT.API_Layer.Dtos.Seo;
using BoilerplateJWT.Infrastructure.Services.Application.Seo;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.Seo
{
    /// <summary>
    /// Tests directs de <see cref="SeoController"/> (feature 09) : l'endpoint public
    /// <c>GET /api/seo/sitemap-inventory</c> relaie tel quel l'inventaire du service.
    /// </summary>
    public class SeoControllerTests
    {
        private sealed class StubSeoInventoryService : ISeoInventoryService
        {
            public IReadOnlyList<SitemapInventoryItem> Inventory { get; init; } =
                Array.Empty<SitemapInventoryItem>();

            public Task<IReadOnlyList<SitemapInventoryItem>> GetInventory() =>
                Task.FromResult(Inventory);
        }

        [Fact]
        public async Task GetSitemapInventory_ReturnsOkWithServicePayload()
        {
            SitemapInventoryItem item = new("module", "prise-en-main", "fr", Guid.NewGuid(), DateTime.UtcNow);
            SeoController controller = new(new StubSeoInventoryService { Inventory = new[] { item } });

            IActionResult result = await controller.GetSitemapInventory();

            var payload = ControllerTestHelpers.OkValue<SitemapInventoryItem[]>(result);
            Assert.Same(item, Assert.Single(payload));
        }

        [Fact]
        public async Task GetSitemapInventory_EmptyInventory_ReturnsOkEmptyList()
        {
            SeoController controller = new(new StubSeoInventoryService());

            IActionResult result = await controller.GetSitemapInventory();

            object body = ControllerTestHelpers.OkBody(result);
            Assert.Empty((IReadOnlyList<SitemapInventoryItem>)body);
        }
    }
}
