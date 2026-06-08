using BoilerplateJWT.API_Layer.Dtos;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Data
{
    /// <summary>
    /// Pagination factorisée pour les requêtes EF Core, matérialisée dans le
    /// <see cref="PagedResult{T}"/> existant. Émet un <c>COUNT</c> (total non
    /// paginé) puis la fenêtre <c>OFFSET</c>/<c>LIMIT</c>.
    /// </summary>
    public static class QueryablePagingExtensions
    {
        /// <summary>
        /// Compte le total puis matérialise la page <c>[offset, offset + limit[</c>.
        /// L'ordre (ORDER BY) doit être défini en amont sur la requête pour une
        /// pagination déterministe.
        /// </summary>
        public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
            this IQueryable<T> query,
            int limit,
            int offset,
            CancellationToken cancellationToken = default)
        {
            int total = await query.CountAsync(cancellationToken);

            List<T> items = await query
                .Skip(offset)
                .Take(limit)
                .ToListAsync(cancellationToken);

            return new PagedResult<T>(items, total, limit, offset);
        }
    }
}
