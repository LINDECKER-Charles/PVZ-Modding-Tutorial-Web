namespace BoilerplateJWT.API_Layer.Dtos.Admin
{
    /// <summary>
    /// Instantané agrégé du back-office admin (feature 35). Tous les compteurs sont calculés
    /// en base via <c>COUNT</c>/<c>GROUP BY</c> (jamais en chargeant les collections), et les
    /// agrégats sont anonymisés (aucun PII). Granularité « jour » des séries = <b>UTC</b>.
    /// </summary>
    /// <remarks>
    /// Règle d'exclusivité des statuts (sans recouvrement) :
    /// <list type="bullet">
    ///   <item><b>Banni</b> = <c>Role == "BANNED"</c> (prioritaire).</item>
    ///   <item><b>Gelé</b> = non banni ET <c>FrozenAt != null</c>.</item>
    ///   <item><b>Actif</b> = ni banni ni gelé.</item>
    /// </list>
    /// </remarks>
    public record AdminOverviewStats(
        int TotalUsers,
        int NewUsers7d,
        int Verified,
        double VerifiedPct,
        int Banned,
        double BannedPct,
        int Frozen,
        int Staff,
        int Moddeurs,
        int OnlineNow,
        int Topics,
        int Comments,
        int ReportsOpen,
        double StorageMo);

    /// <summary>Un point d'une série journalière à valeur unique (ex. inscriptions/jour). <c>Day</c> en UTC.</summary>
    public record DailyCount(DateOnly Day, int Value);

    /// <summary>Un point de la tendance de contenu : sujets et commentaires créés ce jour (UTC).</summary>
    public record ContentPoint(DateOnly Day, int Topics, int Comments);

    /// <summary>Un point de la tendance des signalements : ouverts (créés) vs résolus ce jour (UTC).</summary>
    public record ReportsPoint(DateOnly Day, int Open, int Resolved);

    /// <summary>Une part d'une distribution (label de regroupement + effectif).</summary>
    public record DistributionSlice(string Label, int Value);

    /// <summary>
    /// Agrégat des distributions utilisateurs : rôles (user / moddeur / admin),
    /// statuts (actifs / gelés / bannis) et langues (groupées par <c>PreferredLanguage</c>).
    /// </summary>
    public record AdminDistributions(
        IReadOnlyList<DistributionSlice> Roles,
        IReadOnlyList<DistributionSlice> Statuses,
        IReadOnlyList<DistributionSlice> Languages);

    /// <summary>Nombre de requêtes mutantes par méthode HTTP (POST/PATCH/PUT/DELETE) sur la fenêtre.</summary>
    public record MethodCount(string Method, int Count);

    /// <summary>Un endpoint appelé (méthode + chemin normalisé) et son nombre d'appels sur la fenêtre.</summary>
    public record EndpointHit(string Method, string Path, int Hits);

    /// <summary>Trafic dérivé du journal d'audit : répartition par méthode + top endpoints.</summary>
    public record AdminTraffic(
        IReadOnlyList<MethodCount> Methods,
        IReadOnlyList<EndpointHit> TopEndpoints);
}
