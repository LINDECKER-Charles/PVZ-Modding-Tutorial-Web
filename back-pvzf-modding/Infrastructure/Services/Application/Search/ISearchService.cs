using BoilerplateJWT.API_Layer.Dtos.Search;

namespace BoilerplateJWT.Infrastructure.Services.Application.Search
{
    public interface ISearchService
    {
        /// <summary>
        /// Recherche unifiée mini-cours + topics + tags. <paramref name="q"/> vide est toléré :
        /// lessons/topics renvoyés vides, mais les tags populaires sont tout de même agrégés.
        /// </summary>
        Task<SearchResult> Search(string? q, SearchScope scope, string? language, int limit);
    }
}
