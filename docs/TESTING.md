# Tests — guide d'exécution

Toutes les actions de testing de la roadmap (Phase 3 du [`PLAN-IMPLEMENTATION-GLOBAL.md`](./PLAN-IMPLEMENTATION-GLOBAL.md) : 11, 12, 22, 23, 13) sont câblées derrière un **exécutable unique à la racine** qui affiche un récapitulatif unifié dans le terminal.

## Lancer les tests

Depuis la racine du repo :

```bat
test                       :: tests unitaires (back + front, coverage) + lint  [defaut]
test -All                  :: toutes les suites
test -E2e -A11y            :: parcours e2e + audit accessibilite
test -Responsive           :: verification multi-viewport
test -Contrast             :: contraste : audit tokens + axe color-contrast clair/sombre
test -Lighthouse           :: budgets Lighthouse CI
test -Load                 :: charge k6 (requiert l'API lancee)
test -CoverageThreshold 85 :: echoue si la couverture globale < 85%
test -Help                 :: aide detaillee
```

`test.cmd` délègue à `test.ps1` (le moteur). On peut appeler directement
`pwsh ./test.ps1 -All` sur un poste sans `cmd`.

### Comportement

- **Sans flag** : seules les suites **rapides et sans dépendance externe** tournent
  (unitaires back + front avec coverage, lint front). Idéal en boucle de dev / pre-commit.
- **Suites lourdes** (navigateur, serveur lancé, binaire k6) : sur demande via flags.
- **Graceful skip** : toute suite dont l'outillage est absent est marquée `SKIP`
  (jamais une erreur). Le code de sortie vaut 1 **uniquement** si une suite a `FAIL`
  (ou si le seuil de coverage n'est pas atteint). Les `SKIP` ne font pas échouer.
- **Récap** : tableau `Suite | Statut | Durée | Détail`, suivi du tableau de coverage
  unifié (back + front) quand les unitaires ont tourné.

## Pré-requis par suite

| Suite | Outil | Installation |
|-------|-------|--------------|
| `unit:back` | .NET SDK 10 | déjà présent |
| `unit:front` | Node + Chrome (ChromeHeadless) | `npm install` dans `front-pvzf-modding` |
| `lint:front` | ESLint + angular-eslint | `npm install` |
| `e2e` / `a11y` / `responsive` / `contrast:axe` | Playwright + navigateurs | `npm install` puis `npx playwright install` |
| `contrast:tokens` | Node (aucune dépendance) | `npm install` |
| `lighthouse` | `@lhci/cli` | `npm install` |
| `load:k6` | [k6](https://k6.io) + API back lancée sur `:5050` | binaire k6 sur le PATH |

## Détail des actions

### 11 — Tests unitaires + coverage
- **Back** : `dotnet test -c Release --collect "XPlat Code Coverage"` (xUnit + coverlet).
- **Front** : `ng test --watch=false --code-coverage --browsers=ChromeHeadless` (Karma/Jasmine, reporter cobertura).
- Récap consolidé par `coverage-summary.ps1`. Objectif roadmap : **≥ 85%** — utiliser
  `test -CoverageThreshold 85` pour en faire un gate bloquant (CI).

### 12 — Accessibilité · E2E · Lighthouse
- **Playwright** (`front-pvzf-modding/e2e/`, config `playwright.config.ts`) : le `webServer`
  démarre `npm start` (port 4200) automatiquement.
  - `smoke.spec.ts` : parcours e2e sans backend (accueil, navigation, langue).
  - `a11y.spec.ts` : axe-core (WCAG 2.1 A/AA), zéro violation critical/serious.
- **Lighthouse** (`.lighthouserc.json`) : budgets `a11y/best-practices ≥ 0.90` (error),
  `seo ≥ 0.95` (error), `performance ≥ 0.90` (warn sur dev build — voir
  `.lighthouserc.README.md` pour un run perf représentatif sur build prod).

### 22 — Responsive
- `responsive.spec.ts` : matrice 360×640 / 768×1024 / 1280×800 / 1920×1080, détection
  d'overflow horizontal sur les pages clés.

### 23 — Contraste (thèmes clair + sombre)
- `scripts/audit-token-contrast.mjs` : audit WCAG AA des paires texte/fond des tokens
  (`src/styles/tokens.css`), thème clair **et** sombre, sans navigateur.
- `contrast.spec.ts` : axe `color-contrast` rendu dans les deux thèmes.

### 13 — Charge (k6)
- `load-tests/` : `smoke.js` (sanity), `forum-read.js` (montée en charge lecture),
  `signalr-notifications.js` (hub `[Authorize]` — négociation + handshake WS,
  paramétrable par `__ENV.TOKEN`). SLO de départ dans `lib/config.js`. Cf.
  [`feature/13-test-charge.md`](./feature/13-test-charge.md) et `load-tests/README.md`.

## Recette manuelle

Les vérifications non automatisables (multi-rôles temps réel, SEO multilingue, clavier)
restent dans [`CHECKLIST-TESTS-MANUELS.md`](./CHECKLIST-TESTS-MANUELS.md).
