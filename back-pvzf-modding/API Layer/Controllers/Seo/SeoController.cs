using BoilerplateJWT.Infrastructure.Services.Application.Seo;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Seo
{
    [ApiController]
    [Route("api/seo")]
    public class SeoController : ControllerBase
    {
        private readonly ISeoInventoryService _seoInventory;

        public SeoController(ISeoInventoryService seoInventory)
        {
            _seoInventory = seoInventory;
        }

        /// <summary>
        /// Inventaire des contenus publiés (slug, langue, groupe de traduction) pour
        /// le sitemap dynamique généré par le serveur SSR du front. Public : ne révèle
        /// que des URLs déjà accessibles ; le SSR met le résultat en cache 1 h.
        /// </summary>
        [HttpGet("sitemap-inventory")]
        [RateLimit(30, 1)]
        [ResponseCache(Duration = 600)]
        public async Task<IActionResult> GetSitemapInventory()
        {
            return Ok(await _seoInventory.GetInventory());
        }
    }
}
