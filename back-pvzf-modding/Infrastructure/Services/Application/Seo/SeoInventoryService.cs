using BoilerplateJWT.API_Layer.Dtos.Seo;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Seo
{
    public class SeoInventoryService : ISeoInventoryService
    {
        private readonly AppDbContext _context;

        public SeoInventoryService(AppDbContext context)
        {
            _context = context;
        }

        // Trois requêtes séparées, concaténées en mémoire : un Concat/UNION EF sur des
        // projections hétérogènes n'est pas garanti traduisible (piège Npgsql connu).
        // Inventaire public (sitemap, mis en cache) : règle de visibilité d'un anonyme, donc
        // aucun brouillon ni contenu archivé, quel que soit l'appelant.
        //
        // UpdatedAt = dernière modification VISIBLE de la page (lastmod du sitemap) :
        // un module affiche ses mini-cours publiés, un sujet ses commentaires visibles.
        // Les votes (qui bougent LastActivityAt) ne comptent pas : simple compteur.
        public async Task<IReadOnlyList<SitemapInventoryItem>> GetInventory()
        {
            List<SitemapInventoryItem> modules = (await _context.Modules
                .AsNoTracking()
                .Where(ContentVisibility.Modules(ContentViewer.Anonymous))
                .Select(m => new
                {
                    m.Slug,
                    m.Language,
                    Updated = m.UpdatedAt ?? m.CreatedAt,
                    LatestLesson = m.Lessons
                        .Where(l => l.Status == ContentStatus.Published)
                        .Max(l => (DateTime?)(l.UpdatedAt ?? l.CreatedAt))
                })
                .ToListAsync())
                // Module = mono-langue autonome : pas de regroupement hreflang (groupe null).
                .Select(m => new SitemapInventoryItem(
                    "module", m.Slug, m.Language, null, Latest(m.Updated, m.LatestLesson)))
                .ToList();

            // Mini-cours publiés d'un module publié : un mini-cours publié dans un
            // module brouillon n'est pas atteignable publiquement.
            List<SitemapInventoryItem> lessons = await _context.Lessons
                .AsNoTracking()
                .Where(ContentVisibility.Lessons(ContentViewer.Anonymous))
                .Select(l => new SitemapInventoryItem(
                    "lesson", l.Slug, l.Language, null, l.UpdatedAt ?? l.CreatedAt))
                .ToListAsync();

            List<SitemapInventoryItem> topics = (await _context.Topics
                .AsNoTracking()
                .Where(ContentVisibility.Topics(ContentViewer.Anonymous))
                .Where(t => !t.IsDeleted && t.HiddenByUserId == null)
                .Select(t => new
                {
                    t.Slug,
                    t.Language,
                    t.TranslationGroupId,
                    Updated = t.UpdatedAt ?? t.CreatedAt,
                    LatestComment = t.Comments
                        .Where(c => !c.IsDeleted && c.HiddenByUserId == null)
                        .Max(c => (DateTime?)(c.UpdatedAt ?? c.CreatedAt))
                })
                .ToListAsync())
                .Select(t => new SitemapInventoryItem(
                    "topic", t.Slug, t.Language, t.TranslationGroupId, Latest(t.Updated, t.LatestComment)))
                .ToList();

            List<SitemapInventoryItem> inventory = new(modules.Count + lessons.Count + topics.Count);
            inventory.AddRange(modules);
            inventory.AddRange(lessons);
            inventory.AddRange(topics);
            return inventory;
        }

        private static DateTime Latest(DateTime own, DateTime? child) =>
            child is { } value && value > own ? value : own;
    }
}
