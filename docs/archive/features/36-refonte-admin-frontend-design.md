# 36 · Refonte admin — application du design (front Angular)

> Phase 1 — Feature (refonte design) · Dépend de : [24](24-design-system-composants-partages.md), [32](32-style-global-charte.md), [35](35-refonte-admin-backend-analytics.md) · Débloque : —

## Objectif

Appliquer les maquettes Claude Design du back-office (`design/admin/*`, `design/styles/pvzf-admin.css`, `design/Admin.html`) à l'espace `/admin` Angular existant : charte « parchemin / bois / soleil », graphiques, séparation *Vue d'ensemble* / *Analytics*, profil utilisateur enrichi, diagnostic i18n. Front uniquement ; les données viennent de la fiche [35](35-refonte-admin-backend-analytics.md).

## Contexte (analyse d'écart maquette ↔ code)

L'espace `/admin` existe déjà (`admin-layout`, `admin-nav`, `admin-dashboard`, `admin-users`, `admin-user-detail`, `audit-logs`, `moderation`, `reports`, `logs-download`, `storage-stats`, `dev-test/lang-detection-test`). La maquette en propose une **refonte visuelle complète** et structure le contenu en 7 vues : *Vue d'ensemble*, *Analytics*, *Utilisateurs* (liste + profil), *Signalements*, *Journal d'audit*, *Stockage*, *Diagnostic i18n*. Les écarts principaux :

- Pas de charte PvZ appliquée à l'admin (`pvzf-admin.css` non porté).
- Dashboard actuel = KPIs calculés dans le navigateur, **sans** graphiques ni distinction overview/analytics.
- Aucun composant de **chart** réutilisable (courbe, donut, barres groupées, barres horizontales, sparkline).
- Profil utilisateur sans onglets *Questions / Conversations / Médias / Activité* (les endpoints contenu/messages/médias existent pourtant).
- Le diagnostic i18n est enfoui dans `dev-test/lang-detection-test` ; la maquette en fait une vue de premier niveau (« Diagnostic i18n »).

## Étapes principales — Frontend

### 1. Charte & layout
- Porter `design/styles/pvzf-admin.css` en styles Angular (tokens partagés avec la fiche [32](32-style-global-charte.md)), compatibles **thèmes clair/sombre** (recoupe la fiche [23](23-test-contraste-themes.md)).
- Aligner `admin-layout` / `admin-nav` sur la sidebar + topbar (fil d'Ariane, titre, lead, slot d'actions) de `design/admin/admin-app.jsx`.

### 2. Composants de graphiques réutilisables (`components/admin/charts/`)
- `LineChart` (inscriptions 30 j), `Donut` (rôles, statuts, types de fichiers, méthodes), `GroupBars` (contenu, signalements), `BarsH` (langues, top endpoints), et la sparkline d'overview.
- Sans dépendance lourde si possible (SVG inline) ; sinon réutiliser une lib déjà présente. Données typées via modèles dédiés.

### 3. Vue d'ensemble (`admin-dashboard` → overview)
- Cartes KPI (`AdminKpiCard` existant à restyler), courbe d'inscriptions, donut de répartition des rôles, bandeau « État de la plateforme » (puces santé : en ligne, sujets, commentaires, signalements ouverts, stockage), table « Comptes récents » cliquable.
- **Brancher sur `GET /api/admin/stats/overview` + `/signups` + `/distributions`** (fiche 35) ; supprimer le calcul KPI client sur la liste complète.

### 4. Vue Analytics (nouvelle)
- Cartes KPI de tendance + 6 panneaux : contenu créé (barres groupées), signalements (barres groupées), statuts (donut), langues (barres H), trafic par méthode (donut), top endpoints (barres H). Branché sur `/content`, `/reports`, `/distributions`, `/traffic`.

### 5. Utilisateurs (liste + profil)
- Liste : barre d'outils recherche/rôle/statut/par-page + pagination (réutilise `Pagination` de la fiche 24), pills de rôle/statut/vérifié.
- Profil : en-tête + onglets **Détails** (actions de modération + infos), **Questions**, **Conversations**, **Médias**, **Activité**. Brancher sur les endpoints existants (`/admin/users/{id}/content|messages|media`) + actions de modération (05/33).
- **Note donnée sensible (RGPD)** : conversations/médias en lecture seule, mention explicite « consultation tracée dans le journal d'audit ».

### 6. Signalements / Audit / Stockage
- *Signalements* : file unifiée (sujet/commentaire/message) avec filtres + actions résoudre/rejeter/supprimer (réutilise `AdminReportsController`).
- *Journal d'audit* : multi-filtres (utilisateur, méthode, chemin, code, IP, plage de dates) + export `.jsonl` (existant à restyler).
- *Stockage* : total, par dossier, donut par type, top 10 fichiers + bouton recalculer (existant à restyler).

### 7. Diagnostic i18n (promotion en vue)
- Promouvoir `lang-detection-test` en vue « Diagnostic i18n » de premier niveau dans la nav admin : chaîne de résolution (claim JWT / `Accept-Language`), simulateur `navigator.languages`, langues de l'API.

## Règles projet à respecter (impératif)

- **Aucun émoji** (cf. `CLAUDE.md`). Les maquettes utilisent des émojis comme icônes de repli (U+1F7E2, U+1F6E1, U+1F30D, U+2744, U+1F5D1…) : **les remplacer** par des **SVG inline** (`stroke="currentColor"`, `aria-hidden` si décoratif) ou des **sprites PvZ** (`assets/pvzf/*.png`, `alt=""`). Les glyphes géométriques neutres (`▲ ▾ ✕ ← →`) restent tolérés.
- **i18n** : tout libellé passe par ngx-translate. Le back-office est rédigé en français, mais via clés de traduction (pas de texte figé), cohérent avec l'existant qui utilise déjà `translate`.
- **a11y** : tableaux, onglets (`role="tab"`), filtres et pagination navigables au clavier ; graphiques avec alternative textuelle / `aria-label` résumant la donnée.
- **Thèmes** : clair + sombre via tokens.

## Dépendances

- **Amont** : design-system (24) pour Pagination/EmptyState/pills, charte globale (32), et **surtout** les endpoints d'agrégation de la fiche [35](35-refonte-admin-backend-analytics.md).
- **Aval** : —

## Fichiers impactés

- `front/src/app/components/admin/` (layout, nav, dashboard/overview, nouvelle vue analytics, users, user-detail, reports, audit-logs, storage-stats, diagnostic i18n)
- `front/src/app/components/admin/charts/` (nouveaux composants graphiques)
- `front/src/app/services/request/admin/admin-request.ts` (appels `stats/*`)
- `front/src/app/models/admin/` (modèles overview/séries/distributions)
- `front/src/app/components/admin/admin.routes.ts` + `admin-nav.html` (route + entrée « Diagnostic i18n », séparation overview/analytics)
- Fichiers i18n (clés `admin.*`)
- `front/src/app/assets/pvzf/` (sprites manquants référencés par la maquette)

## Points d'attention

- **Ne pas dupliquer** la logique KPI côté client : consommer les agrégats serveur (fiche 35).
- **Sprites** : confirmer la présence des assets référencés (`mascotte-*`, `sun`, `gold-badge`, `bubble`, `brain`, `paper`, `book`, `warning`, `plant`, `check`) ; sinon importer depuis `design/assets/`.
- **Charts SSR** : s'assurer que les graphiques se rendent correctement en SSR (ou se dégradent proprement).
- **Cohérence modération** : réutiliser les actions/rôles des fiches 05/33/34 (pas de nouvelle logique d'autorisation côté front).

## Critères d'acceptation

- Les 7 vues de la maquette sont portées et stylées à la charte PvZ, en clair et sombre.
- L'overview et l'analytics affichent des graphiques alimentés par `api/admin/stats/*` ; plus aucun calcul KPI sur la liste complète des utilisateurs.
- Le profil utilisateur expose les onglets Questions / Conversations / Médias / Activité avec la mention RGPD et la lecture seule des données sensibles.
- **Zéro émoji** dans le rendu : icônes en SVG `currentColor` ou sprites PvZ ; tout texte via i18n.
- a11y et contraste validés (recoupe 12/23) ; navigation clavier opérationnelle.
