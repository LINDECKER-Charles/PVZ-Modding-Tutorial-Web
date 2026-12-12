[Documentation](../README.md) › Exécution des tests

# Tests — guide d'exécution

Toutes les actions de testing de la roadmap (Phase 3 du [`PLAN-IMPLEMENTATION-GLOBAL.md`](../archive/plans/PLAN-IMPLEMENTATION-GLOBAL.md) : 11, 12, 22, 23, 13) sont câblées derrière un **exécutable unique à la racine** qui affiche un récapitulatif unifié dans le terminal.

## Lancer les tests

Depuis la racine du repo :

```bat
test                       :: tests unitaires (back + front, coverage) + lint  [defaut]
test -All                  :: toutes les suites
test -E2e -A11y            :: parcours e2e + audit accessibilite
test -Responsive           :: verification multi-viewport
test -Contrast             :: contraste : audit tokens/regles CSS + axe et sondes pixel clair/sombre
test -Lighthouse           :: budgets Lighthouse CI
test -Load                 :: charge k6 (requiert l'API lancee)
test -CoverageThreshold 85 :: echoue si la couverture globale < 85%
test -Help                 :: aide detaillee
```

`test.cmd` délègue à `test.ps1` (le moteur). On peut appeler directement
`pwsh ./test.ps1 -All` sur un poste sans `cmd`.

Raccourci dédié à la feature 12 : `test-e2e` (voir section ci-dessous).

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
| `contrast:tokens` | Node + postcss (devDependency) | `npm install` |
| `lighthouse` | `@lhci/cli` | `npm install` |
| `load:k6` | [k6](https://k6.io) + API back lancée sur `:5050` | binaire k6 sur le PATH |

## Détail des actions

### 11 — Tests unitaires + coverage
- **Back** : `dotnet test -c Release --collect "XPlat Code Coverage"` (xUnit + coverlet).
- **Front** : `ng test --watch=false --code-coverage --browsers=ChromeHeadless` (Karma/Jasmine, reporter cobertura).
- Récap consolidé par `coverage-summary.ps1`. Objectif roadmap : **≥ 85%** — utiliser
  `test -CoverageThreshold 85` pour en faire un gate bloquant (CI).

### 12 — Accessibilité · E2E · Lighthouse

Commande racine dédiée :

```bat
test-e2e          :: e2e + a11y + lighthouse (suites de la feature 12)
test-e2e -Full    :: + responsive + contraste (toutes les suites navigateur)
test-e2e -Help    :: aide detaillee
```

`test-e2e.cmd` délègue à `test-e2e.ps1`, wrapper mince sur `test.ps1 -E2e -A11y -Lighthouse`
(même récap unifié, même code de sortie).

- **Playwright** (`front-pvzf-modding/e2e/`, config `playwright.config.ts`) : le `webServer`
  démarre `npm start` (port 4200) automatiquement.
  - `smoke.spec.ts` : parcours e2e sans backend (accueil, navigation, langue).
  - `journeys.spec.ts` : parcours critiques (forum, tuto, parcours authentifiés),
    rejoués en ≥ 2 langues.
  - `a11y.spec.ts` : axe-core (WCAG 2.1 A/AA) sur les pages clés (accueil, about,
    forum, tuto, légal…), zéro violation critical/serious.
- **Lighthouse** (`.lighthouserc.json`) : build `lighthouse` (optimisations de production)
  servi en SSR, **back Development sur `:5050` requis** ; pages `/en`, `/en/about`,
  `/en/forum`, `/en/tutorial`, `/en/mentions-legales`, navigateur en `en-US`, médiane de
  3 passes. Budgets en erreur : `performance ≥ 0.90`, `a11y / best-practices / seo = 1`,
  LCP, CLS et octets transférés par type ; TBT en avertissement. Détail dans
  `.lighthouserc.README.md`, campagne complète dans [Performance](performance.md).

**Backend et identifiants (optionnels).** Les parcours qui exigent l'API
(`localhost:5050`) sont marqués SKIP si elle n'est pas joignable — jamais un échec.
Variables d'environnement :

| Variable | Rôle |
|----------|------|
| `PVZF_E2E_EMAIL` / `PVZF_E2E_PASSWORD` | compte de test pré-vérifié pour les parcours authentifiés (SKIP si absents) |
| `PVZF_E2E_API` | surcharge de l'URL de l'API (défaut `http://localhost:5050`) |

**Compte E2E seedé en Development.** Au démarrage du back en `Development`
(et uniquement dans cet environnement), `Program.cs` applique les migrations EF
(`Database.MigrateAsync()`) puis exécute `DevelopmentSeeder`
(`Infrastructure/Data/DevelopmentSeeder.cs`) : création idempotente d'un compte
**email vérifié** (`IsVerified = true`), rôle `USER`, via le même chemin que
l'inscription réelle (`UserFactory` : hash bcrypt + slug unique). Identifiants lus
dans `appsettings.Development.json`, section `E2e:TestUser` :

| Clé | Défaut |
|-----|--------|
| `E2e:TestUser:Email` | `e2e@local.test` |
| `E2e:TestUser:Password` | `E2e!Local-Passw0rd` |

Ce mot de passe par défaut est **local-only** (DB de dev / DB éphémère CI), versionné
sciemment — ce n'est pas un secret. Le seed est silencieux si le compte existe déjà ;
il ne resynchronise pas le mot de passe (supprimer la ligne en DB pour re-seeder).

**Défaut automatique de `test-e2e`.** Si `PVZF_E2E_EMAIL`/`PVZF_E2E_PASSWORD` sont
absents **et** que le back répond sur `localhost:5050`, `test-e2e.ps1` pose les
identifiants du compte seedé ci-dessus avant de déléguer à `test.ps1` — les parcours
authentifiés (groupe C) s'exercent donc sans configuration dès que le back tourne en
Development. Toute valeur déjà présente dans l'environnement reste prioritaire ;
sans back joignable, comportement inchangé (SKIP).

**Intégration CI.** Workflow [`e2e-pvzf-modding.yml`](../../.github/workflows/e2e-pvzf-modding.yml)
(`pull_request` vers `dev`/`main` + `workflow_dispatch`) :

1. service `postgres:16` éphémère (DB `pvzf_e2e`) ;
2. back lancé en `Development` (`dotnet run --no-launch-profile`, connection string
   surchargée par `ConnectionStrings__DefaultConnection`) → migrations + seed au
   démarrage, attente du port 5050 puis vérification du login du compte seedé (200) ;
3. `npm ci` + `npx playwright install --with-deps chromium` ;
4. `npm run e2e` puis `npm run test:a11y` avec `CI=1` et `PVZF_E2E_*` du compte seedé
   (le dev server `:4200` est lancé par le `webServer` Playwright) ;
5. en cas d'échec : upload de `playwright-report/`, `test-results/` et du log du back.

**Artefacts.** `front-pvzf-modding/playwright-report/` (rapport HTML, traces, captures)
et `front-pvzf-modding/.lighthouseci/` (rapports Lighthouse par URL).

### 22 — Responsive
- `responsive.spec.ts` : matrice 360×640 / 768×1024 / 1280×800 / 1920×1080, détection
  d'overflow horizontal sur les pages clés.

### 23 — Contraste (thèmes clair + sombre)
- `scripts/audit-token-contrast.mjs` (`npm run audit:contrast`), sans navigateur, clair
  **et** sombre :
  - matrice des tokens (`tokens.css`, `admin-theme.css`) : encres sur chaque surface et
    chaque teinte, encres « on-fill », encres scéniques (bois, nuit, ciel), callouts,
    bordures de contrôle et anneaux de focus à 3:1 ;
  - audit des règles CSS (`scripts/contrast/rule-audit.mjs`) : toute règle qui peint
    texte + fond, états (`:hover`, `.is-active`…) et surcharges sombres fusionnés, plus
    chaque `outline` de `:focus*` à 3:1 (un anneau en retrait, `outline-offset` négatif,
    est mesuré sur le fond de l'élément) ; exceptions motivées dans `ALLOW` ;
  - `outline` de `:focus*` déclaré dans un `@layer` : refusé, l'anneau global
    `:focus-visible` de `base.css` est hors couche et l'emporte toujours ;
  - opacité d'un état désactivé (`:disabled`, `[disabled]`, `.is-disabled`, modificateur
    BEM `--disabled`) sous `--disabled-opacity` (0,7) ;
  - tokens consommés mais jamais déclarés (fallbacks silencieux).
- `contrast.spec.ts`, rendu dans les deux thèmes : axe `color-contrast`, sonde pixel du
  texte posé sur dégradé / image (axe le laisse « incomplete », texte désactivé tenu à
  3:1) et sonde des anneaux de focus, mesurés sur les pixels réels : 15 arrêts clavier
  depuis le haut de page puis 15 depuis `main` (`e2e/contrast-probes.ts`), plus le panneau
  ouvert d'`app-select` par habillage (`nav`, `pill`, `compact`). Chaque côté d'anneau
  n'est mesuré que sur sa portion droite (hors coins arrondis) ; un contrôle natif masqué
  (case à cocher) est jugé sur le frère stylé qui porte son anneau ; le texte coupé par un
  conteneur à défilement n'est mesuré que sur sa partie visible. Pages publiques toujours ;
  pages API (forum, tutoriel, recherche, détails, erreur de connexion) si l'API répond ;
  pages membre si `PVZF_E2E_EMAIL`/`PVZF_E2E_PASSWORD` ; back-office si
  `PVZF_E2E_ADMIN_EMAIL`/`PVZF_E2E_ADMIN_PASSWORD` (rôle modérateur ou plus).
- `PVZF_E2E_BASE_URL` vise un front déjà lancé (autre port, stack Docker) sans démarrer
  de serveur de dev ; `PVZF_E2E_API` l'API correspondante.
- Contrat des tokens : `--focus-ring` sur les surfaces du thème ; un conteneur scénique
  fixe (bois, nuit, ciel, code) le re-pointe sur `--focus-ring-on-dark` /
  `--focus-ring-on-light` ; `--border-control` pour le contour des champs ; `--ink-on-*`
  pour le texte posé sur un aplat fixe ; `--disabled-opacity` pour les états désactivés ;
  un anneau posé sur la bande claire `--glow-fusion` prend `--focus-ring-on-light` dans les
  deux thèmes ; un panneau collant se cale sur `--sticky-top` (sous l'en-tête collant).

### 13 — Charge (k6)
- `load-tests/` : `smoke.js` (sanity), `forum-read.js` (montée en charge lecture),
  `signalr-notifications.js` (hub `[Authorize]` — négociation + handshake WS,
  paramétrable par `__ENV.TOKEN`). SLO de départ dans `lib/config.js`. Cf.
  [`feature/13-test-charge.md`](../archive/features/13-test-charge.md) et `load-tests/README.md`.

## Recette manuelle

Les vérifications non automatisables (multi-rôles temps réel, SEO multilingue, clavier)
restent dans la [recette manuelle](recette-manuelle.md).
