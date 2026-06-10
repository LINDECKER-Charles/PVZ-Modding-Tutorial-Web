using BoilerplateJWT.API_Layer.Dtos.Admin;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Stats
{
    /// <summary>
    /// Couche analytique du back-office admin (feature 35) : KPIs, séries temporelles,
    /// distributions et trafic. Tout est agrégé en base (<c>COUNT</c>/<c>GROUP BY</c>) ou
    /// borné en mémoire sur des fenêtres courtes ; aucun PII n'est exposé. La granularité
    /// « jour » des séries est l'<b>UTC</b>.
    /// </summary>
    public interface IAdminStatsService
    {
        /// <summary>KPIs de la vue d'ensemble, servis par une seule passe agrégée.</summary>
        Task<AdminOverviewStats> GetOverviewAsync(CancellationToken ct = default);

        /// <summary>Inscriptions par jour sur les <paramref name="days"/> derniers jours (jours à 0 inclus).</summary>
        Task<IReadOnlyList<DailyCount>> GetSignupsAsync(int days = 30, CancellationToken ct = default);

        /// <summary>Contenu (sujets + commentaires) créé par jour, jours à 0 inclus.</summary>
        Task<IReadOnlyList<ContentPoint>> GetContentTrendAsync(int days = 14, CancellationToken ct = default);

        /// <summary>Signalements ouverts (créés) vs résolus par jour, jours à 0 inclus.</summary>
        Task<IReadOnlyList<ReportsPoint>> GetReportsTrendAsync(int days = 14, CancellationToken ct = default);

        /// <summary>Distributions utilisateurs : rôles, statuts, langues.</summary>
        Task<AdminDistributions> GetDistributionsAsync(CancellationToken ct = default);

        /// <summary>Décompte des requêtes mutantes par méthode HTTP (audit, mémoïsé).</summary>
        Task<IReadOnlyList<MethodCount>> GetTrafficByMethodAsync(int days = 30, CancellationToken ct = default);

        /// <summary>Top endpoints appelés (méthode + chemin normalisé), mémoïsé.</summary>
        Task<IReadOnlyList<EndpointHit>> GetTopEndpointsAsync(int days = 30, int top = 7, CancellationToken ct = default);
    }
}
