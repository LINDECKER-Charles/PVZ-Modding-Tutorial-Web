# FIX-12 · Rapport de correctifs — A11y / Playwright / Lighthouse

> Issu du premier run complet de l'étape 12 (`test-e2e.cmd`, 10 juin 2026, back Development sur :5050).
> Résultat brut : `e2e` FAIL (6/32), `a11y` FAIL (10/28), `lighthouse` PASS avec perf en warn (0.36–0.49 vs cible 0.90).

## État au 11 juin 2026 — fixes appliqués et vérifiés

Appliqué et vert (a11y 64 tests deux thèmes stable ×2 runs, journeys+smoke 86/86, contraste+responsive 120/120, unitaires front 1341/1341, `audit:contrast` 26/26, build OK) :

- **P1-1, P1-2** (tokens clair, pattern boutons verts, callouts) + dette dark : `--ink-subtle` dark `#a4a7ba`, callout tip du home sur la palette theme-aware, `.nav-link-active` et `.eyebrow` en encre fixe sur pastille or, `.btn`/`.active` de la bibliothèque de blocs en `--ink-inverse` (suit le fond accent dans les deux thèmes). Le gate a11y scanne désormais **les deux thèmes** (64 tests).
- **P1-3** (hydratation SSR) : `data-app-hydrated` posé par `afterNextRender` dans `app.ts`, helper `gotoReady` utilisé par tous les parcours interactifs, workers locaux cappés à 4, branches fail-open supprimées.
- **P2-A11y 1, 2** (`<pre>` focusable, `.views-chip`) + 3 (`counter-vote` : aria-label paramétré `forum.stats.upvotesLabel`, 8 catalogues).
- **Durcissement anti-flaky des suites** (découvert pendant la vérification) : thème appliqué avant premier paint + attente `data-theme` + neutralisation des transitions avant scan axe (la transition de thème 450 ms faisait mesurer des couleurs interpolées — faux positifs ET faux négatifs) ; `networkidle` contre les reloads Vite à froid ; readiness `waitForPageReady` (h1) au lieu de `main` dans contrast/responsive (toutes les pages n'ont pas de landmark `main` — voir reste à faire).
- **Connu, filtré explicitement** : les 401/429 des probes d'auth anonymes sont exclus du gate « zéro erreur runtime » des journeys (filtre conservé pour le cas « témoin présent + cookie expiré », une salve unique reste légitime).

## État au 11 juin 2026 (nuit) — backlog P1-4/P2/P3 traité

Tout le « reste à faire » ci-dessous est livré et vérifié (back 1273/1273, front 1349/1349, e2e 40/40 — groupe C exercé via compte seedé —, a11y 56+8 skips data, responsive 80/80, contraste 40/40, Lighthouse PASS) :

- **P1-4** : LHCI mesure le build prod SSR (config `lighthouse` dans angular.json, `environment.lighthouse.ts` API localhost, compression Express dans server.ts, build pré-lancé par `test:lighthouse`, `node dist/.../server.mjs` en startServerCommand — NE PAS remettre le build dans startServerCommand : le ready-pattern timeoute pendant le build et Lighthouse mesure un 404). CORS Development étendu à :4000 (origine du serveur SSR mesuré). Budgets initial resserrés 1.3/1.6 MB. gsap/ScrollTrigger de hero-elem en import dynamique fail-open.
- **Scores finaux (médiane sur 3 runs, build prod, back up)** : a11y **100**, best-practices **100**, SEO **100** sur les 4 pages ; perf 59–72 (warn, cible 0.90) — le solde perf est une campagne dédiée : LCP 5–6 s sous throttling mobile simulé (fonts display, LCP hero, `inlineCritical` à évaluer vs CSP nonce).
- **Avatar** : `/api/user/public/{slug}/pdp` sert une vignette WebP 128 px générée à la demande avec cache disque (`?w=` snappé sur {32,64,128,256}, `?size=full` préservé), `Cache-Control: public, max-age=86400` + ETag/304 ; endpoint authentifié en `private, no-cache`.
- **401 anonymes** : témoin de session `localStorage['pvzf.session']` — zéro requête d'auth au bootstrap sans témoin, purge sur 401/403, conservé sur erreur réseau. errors-in-console = 1.0 partout.
- **Landmarks `<main>`** : 12 pages corrigées (forum liste/détail, curriculum, blocks, discovery, module-detail/import, notifications, lesson-detail, éditeurs module/leçon, admin-analytics).
- **data-testid** posés (lang-select, login/register-submit, password-checklist/requirement/match, form-alert, theme-toggle, account-menu, logout) et specs migrées dessus.
- **Artefacts par suite** : test.ps1 archive playwright-report/test-results dans `.test-artifacts/<suite>/` après chaque suite (PASS et FAIL).
- **Rate-limit env-aware** : limite ×10 en Development au niveau du filtre (Register 30/60 s en dev, 3/60 s en prod).
- **Compte E2E seedé** : `Database.Migrate()` + `DevelopmentSeeder` (Development uniquement) créent `e2e@local.test` vérifié (config `E2e:TestUser`) ; test-e2e.ps1 pose les credentials par défaut si le back répond ; workflow CI `.github/workflows/e2e-pvzf-modding.yml` (postgres service + back Development + e2e/a11y + artefacts).
- **Bug back réel corrigé au passage** : logins simultanés du même compte → `DbUpdateConcurrencyException` 500 (course sur la ligne refresh token, delete + insert sous index unique UserId) → catch/retry race-safe dans RefreshService, 4 tests ajoutés. Le dernier login gagne, plus jamais de 500.

Reste (campagne perf dédiée, non bloquant — budget perf volontairement en warn) : LCP/FCP vers 0.90 (fonts, hero, critical CSS), et la relecture PO des nouveaux libellés i18n `forum.stats.upvotesLabel`.

## Synthèse exécutive

| Critère | État | Cause dominante | Effort vers le vert |
|---|---|---|---|
| A11y (axe) | 11 violations uniques, toutes `serious`, 0 `critical` | Palette claire : `--leaf` et `--ink-subtle` sous 4.5:1 | Faible — 2 tokens transverses + 6 fixes ponctuels |
| Playwright | 6 échecs, cause racine unique | Course interaction vs hydratation SSR (zoneless + 12 workers sur un seul `ng serve`) | Faible — marqueur d'hydratation + helper + cap workers |
| Lighthouse | Perf 0.36–0.49 **non représentative** (mesure sur dev server) | `ng serve` non minifié/compressé ; vrais sujets : avatar 1,25 MB, 401 console, contrastes | Moyen — re-mesurer sur build prod SSR d'abord |

Ordre recommandé : **P1 (mesure fiable + fixes transverses) → P2 (ponctuels) → P3 (durcissement)**.

---

## P1 — Correctifs structurants

### 1. Tokens de contraste (corrige ~7 des 11 violations axe + les latentes)

`src/styles/tokens.css`, thème clair uniquement (le dark passe) :

- `--accent-strong: var(--leaf-deep);` (au lieu de `var(--leaf)` #4a8b2c, 3.4:1 → 5.2:1 sur parchment). Utilisé comme couleur de texte par ~40 règles (skip-link, liens, breadcrumbs, kickers, menus, markdown).
- `--ink-subtle: #75634b;` (au lieu de #8a795f, 3.44:1 → 4.7:1). Corrige `.result-range`, `.reactions-label` et tous les usages latents.
- 8 tokens callout `--co-*-accent` à assombrir (consommés uniquement par `.co-name`, les bordures sont des tokens séparés — identité visuelle préservée) :
  `--co-prereq-accent: #565e66` · `--co-steps-accent: #255d7b` · `--co-tip-accent: #8a5a08` · `--co-idea-accent: #9d3f63` · `--co-example-accent: var(--leaf-deep)` · `--co-warning-accent: #8a5a08` · `--co-danger-accent: var(--danger-deep)` · `--co-lore-accent: var(--wood)`

### 2. Pattern « crème sur --leaf » des boutons verts (3 occurrences gateées + latentes)

Le texte crème sur `--leaf` ne peut pas atteindre 4.5:1, et le `-webkit-text-stroke` sombre hérité du `.btn-primary` charte aggrave la mesure axe :

- `src/styles/input.css:129-144` `.btn-leaf` : `background: var(--leaf-deep)` (6.06:1), supprimer `-webkit-text-stroke`/`paint-order`, passer bordure/ombre sur `var(--outline)` pour garder le relief sticker.
- `topic-list.css:327-331` `.sort-option.is-active` : idem (`--leaf-deep` + ombre `--outline`).
- `block-library.css:112` `.btn-primary` local : ajouter `-webkit-text-stroke: 0` (le fond `--accent` passe déjà ; renommer la classe locale serait sain, collision avec la grammaire charte).
- Latents même pattern à traiter dans la foulée : `pvz-editor.css:375-378`, `messaging.component.css:76-78, 307-309`.

### 3. Testabilité SSR : marqueur d'hydratation (corrige les 6 échecs E2E)

Cause racine unique des 6 échecs : interactions Playwright lancées sur la page SSR avant hydratation (zoneless + `withEventReplay` ne suffit pas quand le bootstrap dépasse la fenêtre d'expect, le dev server étant saturé par 12 workers). Aucun bug applicatif — chaque scénario passe sur l'autre projet ou plus tard dans le run.

- `src/app/app.ts` : `afterNextRender(() => document.documentElement.setAttribute('data-app-hydrated', ''))`.
- `e2e/helpers.ts` : helper `gotoReady(page, path)` = goto + `page.locator('html[data-app-hydrated]').waitFor()` ; à utiliser dans tout test qui interagit (forms, select, toggles).
- `playwright.config.ts` : `workers: isCI ? 1 : 4` (12 contextes sur un seul `ng serve` SSR = condition d'échec systématique).

### 4. Lighthouse : mesurer le build prod SSR (préalable à toute optimisation perf)

Les scores 0.36–0.49 sont des artefacts de `ng serve` (non minifié, non compressé, vite deps 873 KB, `@vite/client`, HMR WebSocket qui casse le bf-cache, FCP/LCP 22–40 s sous throttling sur ~6 MB). `.lighthouserc.json` :

- `startServerCommand`: build prod + `node dist/pvzf-modding/server/server.mjs` (PORT 4000), `startServerReadyPattern` adapté au log Express (le pattern `Local:` est spécifique à ng serve), URLs sur :4000, `numberOfRuns: 3`.
- En CI : séparer le `npm run build` en step dédié, ne garder que le serveur en startServerCommand.
- Contrainte : l'environnement prod pointe l'API same-origin — prévoir une config build « préprod locale » ou proxy pour des pages forum peuplées.
- Re-mesurer, puis ne traiter que ce qui reste sous 0.90.

---

## P2 — Correctifs ponctuels

### A11y (reste du gate axe)

1. `home.component.html:181` : `<pre>` scrollable du teaser non focusable (mobile) → `tabindex="0"` + `aria-label` (clé `home.teaser.codeAriaLabel` existante) + `:focus-visible`, comme le composant partagé `shared/code-block`.
2. `topic-detail.html:88-91` `.views-chip` : `aria-label` interdit sur div générique → supprimer l'aria-label et les `aria-hidden` (le texte visible porte la sémantique). Bonus : fait disparaître le bug i18n de pluriel (`"{{count}} view"`).
3. `button.up-inline.counter-vote.is-static` (forum, signalé par Lighthouse) : `label-content-name-mismatch` — l'aria-label doit contenir le texte visible.
4. `span.lesson-num` (tutorial, signalé par Lighthouse) : contraste à vérifier après le fix tokens P1.

### Lighthouse — vrais problèmes qui resteront en prod

1. **Avatar forum 1 251 KB** servi plein format par `/api/user/public/{slug}/pdp`, sans `Cache-Control`, affiché en vignette : dérivé back ~96–128 px AVIF/WebP + cache long versionné. Impact perf réel le plus fort (~6 s de réseau Slow 4G à lui seul).
2. **401 console pour les anonymes** (`GET /api/auth` puis `POST /api/auth/refresh`) : plafonne Best Practices à 0.96 partout, restera vrai en prod → ne sonder la session que si un témoin existe (cookie non-HttpOnly / flag localStorage), ou réponse 204 côté back sur le probe anonyme.
3. `mascotte-idle.288.avif` hors viewport non lazy (`loading="lazy"`) ; `sun.480.avif` surdimensionné (dérivé plus petit / srcset).

### E2E — robustesse des specs

1. Durcir les tests fail-open : `journeys.spec.ts:137` (login gating) et la fin du test checklist passent trivialement sur page non hydratée — supprimer la branche `isDisabled()` après le fix P1-3.
2. Rate limit register `[RateLimit(3, 60)]` (`AuthController.cs:84`) : 2 registers/run + retries CI = 429 garanti à terme → limite env-aware (plus haute en Development) ; prévoir le nettoyage des comptes `e2e-<stamp>` créés.

---

## P3 — Durcissement / dette

1. **`data-testid`** sur les points d'interaction des specs (lang switcher, submits, checklist, alertes) : les sélecteurs actuels sont couplés aux classes CSS.
2. **Artefacts par suite** : l'orchestrateur enchaîne e2e puis a11y dans les mêmes `test-results/`/`playwright-report/` — les artefacts du run en échec sont écrasés avant analyse. Donner un `outputDir`/`PLAYWRIGHT_JSON_OUTPUT_NAME` par suite ou archiver entre les étapes.
3. **Budgets `angular.json`** : 4 MB warn / 5 MB error sur le bundle initial = garde-fou inopérant. Resserrer après la mesure prod (ordre de grandeur 800 KB warn / 1 MB error, à calibrer).
4. **`inlineCritical: true`** à évaluer pour le FCP prod — valider la compatibilité avec la CSP nonce SSR (`server.ts`) ; sinon documenter le trade-off.
5. Vérifier au build prod la répartition des chunks : `gsap`+`ScrollTrigger` importés statiquement dans `hero-elem.ts`, Prism + ~13 langages dans `markdown.service.ts` — si l'un remonte dans le bundle initial, passer en import dynamique (pattern SignalR/reveal déjà en place).
6. Gate a11y en thème sombre : le run actuel ne scanne que le clair ; repasser axe en `.dark` après les fixes tokens (valeur dark de `--ink-subtle` #8a8da3 à vérifier).
7. Hors périmètre de ce run, à couvrir ensuite : parcours authentifiés (groupe C — fournir `PVZF_E2E_EMAIL`/`PVZF_E2E_PASSWORD` d'un compte pré-vérifié), modération et temps réel SignalR (orchestration multi-sessions), intégration CI de `test-e2e`.

---

## Détails de mesure

- A11y : 5 pages en échec × 2 projets (home, forum, topic détail, blocks, donation) ; détail des ratios mesurés et fixes calculés (formule WCAG sur fonds alpha-blendés) dans l'analyse — toutes les valeurs proposées repassent 4.5:1.
- Lighthouse (dev server) : CLS = 1.0 partout, SEO = 1.0, A11y 0.96–1.0, BP 0.96 ; perf détruite par FCP/LCP/SI (22–40 s) + TBT (290–768 ms) sur bundles non optimisés.
- E2E : 26/32 passés ; les 6 échecs documentés ci-dessus (P1-3) avec call logs prouvant l'état SSR figé (polls identiques sur 10 s).
