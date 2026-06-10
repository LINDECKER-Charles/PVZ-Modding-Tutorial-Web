# 35 · Refonte admin — backend analytics & agrégats du dashboard

> Phase 1 — Feature (refonte design) · Dépend de : refacto terminé, [05](./05-role-moderateur.md), [33](./33-systeme-moderation-roles.md), [34](./34-systeme-signalement.md), [19](./19-admin-poids-wwwroot.md) · Débloque : [36](./36-refonte-admin-frontend-design.md)

## Objectif

Fournir les **endpoints d'agrégation** dont le nouveau dashboard admin (maquettes `design/admin/*`) a besoin et qui n'existent pas encore : KPIs calculés côté serveur, séries temporelles (inscriptions, contenu, signalements), distributions (rôles, statuts, langues, méthodes HTTP) et top endpoints. Cette fiche couvre **uniquement le backend** ; l'habillage front est la fiche [36](./36-refonte-admin-frontend-design.md).

## Contexte (analyse d'écart maquette ↔ code)

Le back-office expose déjà beaucoup : `AdminController` (liste/édition/rôle/suppression utilisateurs, contenu/messages/médias d'un utilisateur), `AdminAuditLogController` (journal d'audit filtrable), `AdminReportsController` (signalements), `AdminStorageController` (poids `wwwroot`, recalcul), `ModerationController`, ainsi que les services `AdminUserService`, `AdminContentService`, `AdminModerationService`, `StorageStatsService`, `ReportService`, `AuditLogReader`. Le champ `lastSeen` existe (migration `AddBookmarksReportsAndLastSeen`).

**Ce qui manque** : toute la couche **analytique** des vues *Vue d'ensemble* (`admin-overview.jsx`) et *Analytics* (`admin-overview.jsx` → `AnalyticsView`). Aujourd'hui le dashboard front (`admin-dashboard.ts`) charge **toute** la liste des utilisateurs puis calcule les KPIs dans le navigateur (`bannedCount`, `verificationRate`…). Ça ne passe pas à l'échelle (482+ comptes) et ne couvre ni les tendances ni les distributions exigées par la maquette.

## Données attendues par la maquette (réf. `design/admin/admin-data.js`)

- **KPIs overview** : total utilisateurs, nouveaux 7 j, % vérifiés (+ nombre), % bannis + nombre gelés, staff (admins + moddeurs), en ligne maintenant, sujets publiés, commentaires, signalements ouverts, poids `wwwroot` (Mo).
- **Séries temporelles** : inscriptions/jour sur 30 j ; contenu créé/jour sur 14 j (sujets + commentaires séparés) ; signalements/jour sur 14 j (ouverts vs résolus).
- **Distributions** : rôles (user / moddeur / admin), statuts (actifs / gelés / bannis), langues utilisateurs (fr, en, es, zh, ja, ko, vi…), méthodes HTTP mutantes (POST/PATCH/PUT/DELETE) sur 30 j.
- **Top endpoints** : 7 chemins les plus appelés (méthode + nombre) sur 30 j.

## Étapes principales — Backend

### 1. Service d'agrégation `AdminStatsService`
- Nouveau `IAdminStatsService` / `AdminStatsService` (dossier `Infrastructure/Services/Application/Admin/Stats/`).
- `GetOverview()` → un seul DTO `AdminOverviewStats` (tous les KPIs ci-dessus). Calcul en base via projections/`GROUP BY` EF Core, **jamais** en chargeant toutes les entités en mémoire.
- `GetSignups(int days)` → inscriptions/jour (réutilise la date de création des comptes).
- `GetContentTrend(int days)` → topics + commentaires/jour (s'appuie sur les repositories forum existants).
- `GetReportsTrend(int days)` → ouverts vs résolus/jour (réutilise `ReportService` / entité `Report`).
- `GetDistributions()` → rôles, statuts, langues. La langue par utilisateur vient du claim/préférence existant (cf. i18n) ; sinon « inconnu ».

### 2. Trafic depuis le journal d'audit
- `GetTrafficByMethod(int days)` et `GetTopEndpoints(int days, int top = 7)` calculés à partir de l'audit log (`AuditLogReader` / `AdminAuditLog`). Normaliser les chemins paramétrés (`/api/users/123` → `/api/users/{id}`) pour un regroupement utile.
- Si la volumétrie de l'audit rend l'agrégation coûteuse, prévoir une borne (fenêtre 30 j) et un cache court.

### 3. « En ligne maintenant »
- Compter les comptes dont `lastSeen` est dans une fenêtre courte (ex. < 5 min). Vérifier que `lastSeen` est bien rafraîchi (middleware/heartbeat) ; à défaut, le documenter comme limite.

### 4. Endpoints (controller `AdminStatsController`, `api/admin/stats`)
- `GET /api/admin/stats/overview`
- `GET /api/admin/stats/signups?days=30`
- `GET /api/admin/stats/content?days=14`
- `GET /api/admin/stats/reports?days=14`
- `GET /api/admin/stats/distributions`
- `GET /api/admin/stats/traffic?days=30` (méthodes + top endpoints, ou deux routes)
- Tous réservés `AdminPolicy`, `RateLimit`, réponses `ProblemDetails` en erreur, pagination non requise (agrégats bornés).

### 5. Cache & performance
- Mémoïser les agrégats lourds (distributions, trafic) avec un TTL court (`IMemoryCache`, ex. 60 s), invalidé au besoin. Cohérent avec le cache déjà utilisé par `StorageStatsService`.

### 6. DTOs
- `Dtos/Admin/AdminStatsRecords.cs` : `AdminOverviewStats`, `TimePoint { DateOnly day; int value; }` (ou `topics/comments`, `open/resolved`), `DistributionSlice { string label; int value; }`, `EndpointHit { string method; string path; int hits; }`.

## Dépendances

- **Amont** : refacto terminé ; rôles & modération (05/33/34) pour staff/bannis/signalements ; storage (19) pour le poids `wwwroot` réutilisé dans l'overview.
- **Aval** : la fiche [36](./36-refonte-admin-frontend-design.md) consomme ces endpoints.

## Fichiers impactés

- `back/Infrastructure/Services/Application/Admin/Stats/` (nouveau service + interface)
- `back/API Layer/Controllers/Admin/AdminStatsController.cs` (nouveau)
- `back/API Layer/Dtos/Admin/AdminStatsRecords.cs` (nouveau)
- `back/Infrastructure/.../Logger/AuditLogReader.cs` (méthodes d'agrégation trafic, si non présentes)
- Enregistrement DI (`Program.cs` / module d'injection admin)
- Tests : `back-pvzf-modding.Tests/` (unitaires service + intégration controller)

## Points d'attention

- **Performance** : agréger en SQL (projections, `GROUP BY`), jamais en chargeant les collections. Bornage temporel systématique.
- **Sécurité / RGPD** : agrégats anonymisés ; aucun PII dans les séries. Accès `ADMIN`+ uniquement, tracé par l'audit.
- **Cohérence** : réutiliser les services existants (Report, Storage, Audit) plutôt que de redéfinir la logique métier.
- **Fuseau horaire** : fixer la granularité « jour » sur un fuseau cohérent (UTC ou Europe/Paris) et le documenter, pour que les séries soient stables.
- **i18n** : ces endpoints renvoient des **données**, pas du texte d'UI ; les libellés sont traduits côté front (fiche 36).

## Critères d'acceptation

- Les 6 familles d'endpoints `api/admin/stats/*` répondent, réservées aux admins, en `ProblemDetails` sur erreur.
- L'overview est servi par **une seule** requête agrégée (plus de calcul KPI côté navigateur sur la liste complète).
- Les séries (30 j / 14 j) et distributions correspondent aux structures attendues par `design/admin/admin-data.js`.
- Le trafic (méthodes + top endpoints) est dérivé de l'audit avec normalisation des chemins.
- Couverture de tests sur le service d'agrégation (cas vides, bornes, fuseau) et les endpoints (autorisation, formats).
