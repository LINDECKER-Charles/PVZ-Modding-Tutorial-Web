using BoilerplateJWT.API_Layer.Dtos.Seo;

namespace BoilerplateJWT.Infrastructure.Services.Application.Seo
{
    public interface ISeoInventoryService
    {
        /// <summary>
        /// Inventaire du contenu indexable (modules / mini-cours / topics publiés,
        /// non supprimés, non masqués) avec slug, langue et groupe de traduction.
        /// Consommé par le serveur SSR du front pour générer le sitemap dynamique.
        /// </summary>
        Task<IReadOnlyList<SitemapInventoryItem>> GetInventory();
    }
}
