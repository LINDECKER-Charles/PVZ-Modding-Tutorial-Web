# 12 · Accessibilité · Playwright (E2E) · Lighthouse

> Phase 3 — Tests · Dépend de : [11 Tests unitaires](./11-test-unitaires-coverage.md) + pré-prod (07→10) · Débloque : —

## Objectif

Valider l'application bout-en-bout : **accessibilité** (WCAG), **parcours E2E** automatisés (Playwright) et **budgets de qualité** Lighthouse (perf, SEO, a11y, best practices).

## État existant

- SSR + i18n + meta SEO (features 06/09) → conditions réunies pour des audits crédibles.
- `alt` obligatoire (feature 02) → bon point de départ a11y.
- Aucune suite E2E/Lighthouse automatisée à ce jour (à créer).

## Dépendances

- **Amont** : tests unitaires (11) verts, SEO (09) et i18n (10) en place.
- **Aval** : porte de qualité avant prod.

## Étapes principales

### Accessibilité (WCAG 2.1 AA)
1. Intégrer **axe-core** (via `@axe-core/playwright`) sur les pages clés : accueil, forum (liste + détail + éditeur), tuto (lecture + éditeur), messagerie, notifications, légal.
2. Vérifier : contrastes, navigation clavier, focus visible, labels de formulaires, `aria-*`, ordre de lecture, cibles tactiles.
3. Corriger les violations critiques/sérieuses.

### E2E (Playwright)
1. Installer Playwright (mono ou multi-navigateurs).
2. Scénariser les parcours critiques : inscription/connexion, poser une question + upload image, écrire/lire un tuto, switch de langue (feature 06), envoyer un message (03), recevoir une notification (04), action de modération (05).
3. Multilingue : rejouer les parcours clés dans ≥ 2 langues.
4. Intégrer en CI (artefacts : traces, captures).

### Lighthouse
1. Lighthouse CI avec **budgets** : Perf, A11y, Best Practices, SEO (cible ≥ 90, SEO ≥ 95).
2. Pages mesurées : accueil, un tuto, un topic forum.
3. Faire échouer la CI sous les budgets.

## Fichiers impactés

- Nouveau dossier `e2e/` (Playwright) à la racine ou dans `front/`
- Config Lighthouse CI + budgets
- `devops-pvzf-modding/` (jobs CI)
- Corrections a11y dans les composants front

## Points d'attention

- **Stabilité E2E** : sélecteurs robustes (`data-testid`), attentes explicites, pas de `sleep`.
- **Données de test** : seed/reset d'un environnement de test isolé.
- **Temps réel** : tester SignalR (notif/message) demande une orchestration multi-sessions.
- **Lighthouse en CI** : environnement stable (throttling cohérent) pour éviter le bruit.
- **a11y ≠ axe seul** : compléter par un test clavier manuel sur les parcours sensibles.

## Critères d'acceptation

- axe-core : zéro violation critique/sérieuse sur les pages clés.
- Parcours Playwright critiques verts en CI, dans ≥ 2 langues.
- Lighthouse : Perf/A11y/BP ≥ 90, SEO ≥ 95, budgets bloquants en CI.
