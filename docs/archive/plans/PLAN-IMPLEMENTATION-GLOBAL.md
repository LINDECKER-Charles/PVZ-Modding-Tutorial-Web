# Plan d'implémentation global — Roadmap post-refacto

Ce document est l'**orchestrateur** des fonctionnalités à livrer après le refacto (`PLAN-REFACTORING.md`). Il est conçu pour être donné tel quel à une instance de **Claude Code**, élément par élément.

- Diagramme de dépendances et ordre : [`diagramme-dependances.md`](diagramme-dependances.md)
- Fiche détaillée par élément : [`feature/`](../features/)
- Recette manuelle (toutes features + transverses) : [`CHECKLIST-TESTS-MANUELS.md`](../../qualite/recette-manuelle.md)

## Contexte technique (rappel)

- **Backend** : .NET 10, architecture en couches `API Layer` / `Domain` / `Infrastructure`. EF Core + migrations. SignalR câblé (`NotificationHub` sur `/api/hubs/notification`). Rôles `USER/BANNED/MODDER/ADMIN/SUPER_ADMIN` (`Domain/Authorization/Roles.cs`). Upload sécurisé par magic-number (`FileUploadService`).
- **Frontend** : Angular standalone + signals, SSR, i18n (routing localisé, préfixe d'URL, `loc-link`, `SupportedLanguages`).
- **Pré-requis** : le refacto de `PLAN-REFACTORING.md` doit être terminé (extraction `userId`, `ProblemDetails`, repositories par agrégat, pagination généralisée) avant de démarrer.
- **Graphify** : pour toute question sur le code, lancer `graphify query "<question>"` avant de fouiller (cf. `CLAUDE.md`). Après modification : `graphify update .`.

## Ordre d'exécution

```
Refacto terminé
  └─ Phase 1 (Features) :  01 → 02 → 18 → 04 → 03 → 16 → 05 → 20 → 06 → 14 → 15 → 17 → 19
  └─ Phase 2 (Pré-prod) :  07 → 21 → 08 → 09 → 10
  └─ Phase 3 (Tests)    :  11 → 12 → 22 → 23 → 13 → 39

Refonte design (parallèle Phase 1) :  24 → 32 → (25, 26, 27, 28, 29, 30, 31)
Refonte admin (parallèle Phase 1) :  35 → 36   (35 = back analytics ; 36 = front design)
Modération & signalement        :  33 → 34   (étend 05)
Tutoriel & admin (Phase 1)      :  37 (traduction module, remplace PP-T3) · 38 (explorateur fichiers wwwroot) · 40 (uploads rangés par utilisateur)
Corrections                     :  FIX-backlog (FIX-1 critique d'abord)
Lots avant pré-prod             :  FIX-PREPROD (PP-*) puis FIX-PREPROD-2 (PP2-*) puis FIX-PREPROD-3 (PP3-*), à solder avant 07→10 et les tests
```

> Note d'ordre : **04 (notifications) avant 03 (messagerie)** car la messagerie réutilise le hub SignalR et le centre de notifications. **18** (avatars) suit **02** (Sharp), **16** (photos en MP) suit **03**, **20** (modération MP/images) suit **05**. Les items **15** (palette sticky), **17** (logs admin), **19** (poids wwwroot) sont **indépendants** (front/admin) et peuvent être avancés à tout moment. 06, 07 et 21 sont également indépendants.

## Tableau de bord

| # | Élément | Phase | Dépend de | Fiche | État |
|---|---------|-------|-----------|-------|------|
| 01 | Upload images (Forum + Tuto) | Feature | Refacto | [fiche](../features/01-upload-images-forum-tuto.md) | [x] |
| 02 | Sharp + formats alternatifs + description SEO | Feature | 01 | [fiche](../features/02-sharp-formats-alternatifs-seo.md) | [x] |
| 04 | Système de notifications | Feature | Refacto | [fiche](../features/04-notifications.md) | [x] |
| 03 | Messagerie entre utilisateurs | Feature | 04 | [fiche](../features/03-messagerie.md) | [x] |
| 05 | Rôle modérateur | Feature | 04 | [fiche](../features/05-role-moderateur.md) | [x] |
| 06 | Tutoriels multilingues | Feature | Refacto | [fiche](../features/06-tutoriels-multilingues.md) | [x] |
| 14 | Export / Import Module JSON | Feature | 01, 06 | [fiche](../features/14-export-import-module-json.md) | [x] |
| 18 | Formats alternatifs avatars | Feature | 02 | [fiche](../features/18-avatars-formats-alternatifs.md) | [x] |
| 16 | Photos dans les messages privés | Feature | 03, 01 | [fiche](../features/16-photos-messages-prives.md) | [x] |
| 20 | Modération : MP + images d'un utilisateur | Feature | 05, 03, 01 | [fiche](../features/20-moderation-messages-images-utilisateur.md) | [x] |
| 15 | Éditeur : palette de blocs sticky | Feature | Refacto (indép.) | [fiche](../features/15-editeur-menu-blocs-sticky.md) | [x] |
| 17 | Admin : téléchargement des logs | Feature | Refacto (indép.) | [fiche](../features/17-admin-telechargement-logs.md) | [x] |
| 19 | Admin : poids wwwroot | Feature | Refacto (indép.) | [fiche](../features/19-admin-poids-wwwroot.md) | [x] |
| 33 | Système de modération + rôles | Feature | 05 | [fiche](../features/33-systeme-moderation-roles.md) | [x] |
| 34 | Système de signalement | Feature | 33 | [fiche](../features/34-systeme-signalement.md) | [x] |
| 35 | Refonte admin — backend analytics/stats | Feature | 05, 33, 34, 19 | [fiche](../features/35-refonte-admin-backend-analytics.md) | [x] |
| 36 | Refonte admin — application du design (front) | Feature | 24, 32, 35 | [fiche](../features/36-refonte-admin-frontend-design.md) | [x] |
| 37 | Traduction de module par copie liée (remplace PP-T3) | Feature | 06, 14, 28 | [fiche](../features/37-traduction-module-par-copie.md) | [x] |
| 38 | Admin — explorateur de fichiers wwwroot | Feature | 19, 35 | [fiche](../features/38-storage-explorateur-fichiers.md) | [x] |
| 40 | Storage — organisation des uploads par utilisateur | Feature | 01, 16, 18, 20, 38 | [fiche](../features/40-storage-organisation-par-utilisateur.md) | [x] |
| 07 | Page mentions légales | Pré-prod | — | [fiche](../features/07-preprod-mentions-legales.md) | [x] |
| 21 | Formulaire de contact | Pré-prod | 07 | [fiche](../features/21-preprod-formulaire-contact.md) | [x] |
| 08 | Sharp assets statiques | Pré-prod | 02 | [fiche](../features/08-preprod-sharp-assets-statiques.md) | [x] |
| 09 | Mise en place SEO | Pré-prod | 01,02,06,07 | [fiche](../features/09-preprod-seo.md) | [x] |
| 10 | Check final i18n | Pré-prod | toutes features | [fiche](../features/10-preprod-check-i18n.md) | [x] |
| 11 | Tests unitaires 85% | Test | toutes features | [fiche](../features/11-test-unitaires-coverage.md) | [x] |
| 12 | A11y · Playwright · Lighthouse | Test | 11 + pré-prod | [fiche](../features/12-test-accessibilite-e2e-lighthouse.md) | ☐ |
| 22 | Vérif responsive | Test | 11, 12 | [fiche](../features/22-test-responsive.md) | ☐ |
| 23 | Contrast checker (clair + sombre) | Test | 11, 12 | [fiche](../features/23-test-contraste-themes.md) | ☐ |
| 13 | Tests de charge | Test | 11,03,04 | [fiche](../features/13-test-charge.md) | ☐ |
| 39 | Tests de sécurité | Test | 11, toutes features | [fiche](./feature/39-test-securite.md) | ☐ |

### Refonte design & complétion des pages (features 24–31)

Chantier issu de l'analyse d'écart maquettes Claude Design (`design/`) ↔ code. Surtout front, parallélisable avec les chantiers backend. **24 d'abord** (socle de composants), puis les 7 pages dans l'ordre voulu. Détail et sous-graphe : [`diagramme-dependances.md`](diagramme-dependances.md#refonte-design--complétion-des-pages-features-2431).

| # | Page | Type | Dépend de | Fiche | État |
|---|------|------|-----------|-------|------|
| 24 | Design-system (composants partagés) | Front | Refacto | [fiche](../features/24-design-system-composants-partages.md) | [x] |
| 32 | Style global / charte (+ purge émojis) | Front | 24 | [fiche](../features/32-style-global-charte.md) | ☐ |
| 25 | Refonte Forum (liste) | Front (+back opt.) | 24 | [fiche](../features/25-refonte-forum-liste.md) | [x] |
| 26 | Refonte Détail Question | Front (+back) | 24 | [fiche](../features/26-refonte-detail-question.md) | [x] |
| 27 | Refonte Hub tutoriel | Front | 24 | [fiche](../features/27-refonte-hub-tutoriel.md) | [x] |
| 28 | Page Détail module (NOUVELLE) | Front | 24, 27 | [fiche](../features/28-page-detail-module.md) | [x] |
| 29 | Refonte Éditeur de leçon | Front | 24 | [fiche](../features/29-refonte-editeur-lecon.md) | [x] |
| 30 | Refonte Messagerie | Front (+back) | 24 (16) | [fiche](../features/30-refonte-messagerie.md) | [x] |
| 31 | Refonte Notifications | Front (+back) | 24 | [fiche](../features/31-refonte-notifications.md) | [x] |

> Règle d'or de ce chantier : **appliquer le design sans régresser le code existant** (souvent plus avancé que la maquette). On préserve le temps réel SignalR, l'i18n (pas de texte en dur ni de HTML figé), la modération, l'historique de versions, le multilingue et le gating de progression. Les implications backend (vues/hot/myVote, bookmark/report, tri commentaires, présence en ligne, `actorRole`, suppression unitaire de notif) sont livrables séparément du visuel.

> **Note d'état** : les cases 25→31 sont cochées dans ce tableau, mais l'analyse d'écart montre que le **design n'est en pratique pas/peu appliqué** (forum quasi inchangé, messagerie très minimale, notifications partielles). À re-statuer : les fiches 25→31 détaillent ce qui reste à appliquer pour que ces pages soient réellement « clean ».

### Refonte du back-office admin (features 35–36)

Nouveau chantier issu de l'analyse d'écart des maquettes admin (`design/admin/*`, `design/styles/pvzf-admin.css`, `design/Admin.html`) ↔ code. Découpé en **deux fiches** : le **backend** (couche analytique manquante : KPIs, séries, distributions, trafic depuis l'audit) puis le **frontend** (application de la charte et des 7 vues). **35 d'abord** (les agrégats), puis **36** qui les consomme. Parallélisable avec les autres chantiers de Phase 1.

| # | Élément | Type | Dépend de | Fiche | État |
|---|---------|------|-----------|-------|------|
| 35 | Backend analytics & agrégats du dashboard | Back | 05, 33, 34, 19 | [fiche](../features/35-refonte-admin-backend-analytics.md) | [x] |
| 36 | Application du design (layout, charts, overview/analytics, profil, i18n) | Front | 24, 32, 35 | [fiche](../features/36-refonte-admin-frontend-design.md) | [x] |

> Le back-office expose déjà users/audit/reports/storage/modération ; ces deux fiches **complètent** (analytique manquante) et **habillent** (charte PvZ) sans réécrire la logique métier existante. Règles projet maintenues : **zéro émoji** (SVG `currentColor` / sprites PvZ), i18n systématique, a11y, thèmes clair/sombre.

### Backlog de corrections (FIX)

Lot de fixes investigués, traité comme une feature. Détail : [`feature/FIX-backlog.md`](../features/FIX-backlog.md).

| # | Fix | Type | Priorité | État |
|---|-----|------|----------|------|
| FIX-1 | Restaurer 3 fichiers tronqués (logs + média) | back+front | [rouge] critique | [x] |
| FIX-2 | Purge émojis → SVG/sprites (+ règle CLAUDE.md) | front | haute | [x] |
| FIX-3 | Onglets « Questions »+« Messages » & conversations cliquables | front (+back) | moyenne | [x] |
| FIX-4 | Stockage : visualiser les images | back+front | moyenne | [x] |
| FIX-5 | Ergonomie édition module (slug, brouillons reliés, feedback, lien détail) | front (+back léger) | haute | [x] |

### Dernier lot avant pré-prod (FIX-PREPROD)

Lot de correctifs **à solder avant de passer en pré-prod** (avant 07→10 et la phase de tests), traité comme une feature. Index du lot : [`feature/FIX-PREPROD-backlog.md`](../features/FIX-PREPROD-backlog.md) — chaque `PP-*` a sa **fiche d'implémentation détaillée**.

| # | Fix | Domaine | Type | Fiche | État |
|---|-----|---------|------|-------|------|
| PP-R1 | Nav bar responsive + revue layout (max breakpoints) | Responsive | front | [fiche](../features/PP-R1-navbar-responsive.md) | [x] |
| PP-G1 | Langues : interface ≠ filtrage + persistance des filtres (localStorage) | Global | front | [fiche](../features/PP-G1-gestion-langues-filtres.md) | [x] |
| PP-F1 | Brouillons/Questions : séparation stricte de l'affichage | Forum | front (+back) | [fiche](../features/PP-F1-forum-brouillons-questions.md) | [x] |
| PP-F2 | Upvote/downvote des commentaires | Forum | back+front | [fiche](../features/PP-F2-vote-commentaires.md) | [x] |
| PP-T1 | Boutons sans style sur `/tutorial` | Tutoriel | front | [fiche](../features/PP-T1-tutorial-boutons-style.md) | [x] |
| PP-T2 | Redirection création brouillon → détail module | Tutoriel | front | [fiche](../features/PP-T2-redirect-creation-module.md) | [x] |
| ~~PP-T3~~ | **Obsolète** → repensée en [feature 37](../features/37-traduction-module-par-copie.md) (traduction = copie liée) | Tutoriel | back+front | [fiche](../features/PP-T3-traduction-mini-cours.md) | ⊘ |
| PP-T4 | Bibliothèque de blocs sticky (régression de 15) | Tutoriel | front | [fiche](../features/PP-T4-bibliotheque-blocs-sticky.md) | [x] |
| PP-M1 | Loading à l'envoi d'images en MP | Messagerie | front | [fiche](../features/PP-M1-messagerie-loading-upload.md) | [x] |
| PP-P1 | PDP manquante (tutoriels + profil public) | Photo de profil | front (+back) | [fiche](../features/PP-P1-photo-profil-manquante.md) | [x] |
| PP-S1 | Profil privé : message clair (≠ inexistant) | Interactions | front (+back) | [fiche](../features/PP-S1-profil-prive-message.md) | [x] |
| PP-S2 | Pseudos cliquables (cards questions + tutoriel) | Interactions | front | [fiche](../features/PP-S2-pseudos-cliquables.md) | [x] |

> Note : **PP-T3 est abandonnée** au profit de la [feature 37](../features/37-traduction-module-par-copie.md) (un module = une langue ; une traduction = copie liée en brouillon). Si `Lesson.Language` / export 2.0 ont déjà été introduits par PP-T3, la feature 37 décrit la réconciliation.

### 2ᵉ lot avant pré-prod (FIX-PREPROD-2)

Deuxième vague de correctifs issue de la revue du dashboard et des fixes précédents. Index : [`feature/FIX-PREPROD-2-backlog.md`](../features/FIX-PREPROD-2-backlog.md) — chaque `PP2-*` a sa fiche détaillée. (La grosse demande « traductions » et l'« explorateur de fichiers » de cette revue sont traitées en features [37](../features/37-traduction-module-par-copie.md) et [38](../features/38-storage-explorateur-fichiers.md).)

| # | Fix | Domaine | Type | Fiche | État |
|---|-----|---------|------|-------|------|
| PP2-P1 | PDP absente sur le profil public (re-fix de PP-P1) | Photo de profil | front (+back) | [fiche](../features/PP2-P1-pdp-profil-public.md) | [x] |
| PP2-U1 | Masquer la barre de recherche globale (nav) | UI / Nav | front | [fiche](../features/PP2-U1-masquer-barre-recherche-nav.md) | [x] |
| PP2-F1 | Doublon de PDP sur la card de question | Forum | front | [fiche](../features/PP2-F1-doublon-pdp-card-question.md) | [x] |
| PP2-F2 | Boutons commentaire (téléverser/annuler) sans style | Forum | front | [fiche](../features/PP2-F2-boutons-commentaire-style.md) | [x] |
| PP2-I1 | Upload : suppression du format brut après conversion | Upload / Stockage | back | [fiche](../features/PP2-I1-upload-suppression-format-brut.md) | [x] |

### 3ᵉ lot avant pré-prod (FIX-PREPROD-3)

Troisième vague issue de la revue du **pipeline d'images serveur**. Re-fix de [PP2-I1](../features/PP2-I1-upload-suppression-format-brut.md) et de la [feature 18](../features/18-avatars-formats-alternatifs.md) : le format brut (`x.png`) n'est en pratique **pas supprimé** après conversion WebP, et les **photos de profil** ne reçoivent **pas** de formats alternatifs Sharp. Index : [`feature/FIX-PREPROD-3-backlog.md`](../features/FIX-PREPROD-3-backlog.md). À solder avant la pré-prod (07→10) et les tests.

| # | Fix | Domaine | Type | Fiche | État |
|---|-----|---------|------|-------|------|
| PP3-I1 | Suppression effective du format brut + Sharp sur avatars (formats alternatifs) | Upload / Stockage | back (+front léger) | [fiche](../features/PP3-I1-upload-suppression-brute-avatars-sharp.md) | ☐ |

> Contexte : le pipeline est en grande partie déjà câblé (suppression `TryDeleteRedundantOriginal`, avatars via `GenerateDerivativesAsync(…, AvatarWidths)`) mais n'aboutit pas. Pistes prioritaires (cf. fiche) : travail PP2-I1 **non commité** (absent de `HEAD`) et/ou **échec silencieux de Sharp** (le repli conserve l'original ET ne produit aucun dérivé — explique les deux symptômes).

## Comment lancer Claude Code sur un élément

Pour chaque élément, ouvrir une session Claude Code à la racine du repo et donner un prompt du type :

```
Implémente l'élément <NN> de la roadmap.
Lis d'abord docs/feature/<NN>-<slug>.md (la fiche), docs/diagramme-dependances.md
et CLAUDE.md (utilise `graphify query` pour explorer le code).

Contraintes :
- Respecte l'architecture en couches existante (API/Domain/Infrastructure) et le refacto déjà fait.
- Réutilise l'existant mentionné dans la fiche (ne réécris pas FileUploadService, NotificationHub, Roles, etc.).
- Tous les textes utilisateur passent par des clés i18n (back et front).
- Sécurité côté serveur (le front ne fait que cacher), RateLimit sur les endpoints sensibles.
- Migration EF si le modèle change. Lance `graphify update .` après modification.
- Ajoute les tests unitaires correspondants (objectif 85%, cf. élément 11).

Livrable : code + migration éventuelle + tests, et coche l'élément dans docs/PLAN-IMPLEMENTATION-GLOBAL.md.
Respecte les critères d'acceptation listés en bas de la fiche.
```

Remplacer `<NN>` et `<slug>` par l'élément visé (ex. `01-upload-images-forum-tuto`).

## Règles transverses (valables pour tous les éléments)

1. **Réutiliser avant de créer** : une grande partie est déjà scaffoldée (notifications, hub SignalR, rôles, upload, i18n, `TranslationGroupId`). Chaque fiche liste l'existant.
2. **i18n systématique** : aucun texte en dur, ni côté front ni dans les messages backend (notifications/erreurs). Vérifié en élément 10.
2 bis. **Ergonomie & design (non négociable)** : tout livrable doit être **propre, ergonomique et charté**, pas seulement fonctionnel — le PO ne veut pas avoir à repasser. **JAMAIS d'émoji** (SVG `currentColor` ou sprites `assets/pvzf/*.png` uniquement, règle inscrite dans `CLAUDE.md`). Réutiliser les composants partagés ([24](../features/24-design-system-composants-partages.md)), donner un **feedback clair** sur chaque échec (pas de silence). Détails et corrections : [`feature/FIX-backlog.md`](../features/FIX-backlog.md).
3. **Sécurité** : autorisation côté serveur via `Roles`/`CanActOn`, validation des entrées, `RateLimit`. Le front ne masque que l'UI.
4. **Cohérence des erreurs** : utiliser le contrat `ProblemDetails` issu du refacto.
5. **Performance** : pagination sur toute liste, projection DTO, `AsNoTracking`, attention au coût CPU de Sharp.
6. **Tests** : chaque feature livre ses tests unitaires (plancher 85%).
7. **Graphify** : `graphify query` pour explorer, `graphify update .` après chaque modification.

## Définition de « terminé » (par élément)

- Critères d'acceptation de la fiche remplis.
- Tests unitaires ajoutés et verts ; couverture maintenue ≥ 85%.
- Aucun texte en dur (clés i18n).
- Migration EF appliquée si nécessaire ; `graphify update .` exécuté.
- Élément coché dans le tableau de bord ci-dessus.
