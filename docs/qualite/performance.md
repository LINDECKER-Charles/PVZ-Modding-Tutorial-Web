[Documentation](../README.md) › Performance

# Performance

*Pour les développeurs front et back et les opérateurs. Environ 9 min de lecture.*

Ce que la plateforme fait pour rester rapide, comment on le mesure, et où se trouvent les budgets. Cette page est la page de référence du sujet : les autres pages y renvoient.

- [Leviers en place](#leviers-en-place)
- [Règles pour ne pas perdre ces gains](#règles-pour-ne-pas-perdre-ces-gains)
- [Mesurer](#mesurer)
- [Budgets et seuils](#budgets-et-seuils)
- [Résultats de la campagne de décembre 2026](#résultats-de-la-campagne-de-décembre-2026)
- [Limites de ressources en production](#limites-de-ressources-en-production)
- [Pistes restantes](#pistes-restantes)

---

## Leviers en place

```mermaid
flowchart LR
    V["Visiteur"] --> E["Edge Caddy<br/>TLS"]
    E --> N["nginx<br/>routage par chemin"]
    N -- "/" --> S["web-ssr<br/>SSR à la demande<br/>compression, cache HTTP"]
    N -- "/api, /uploads" --> A["api<br/>Kestrel"]
    S -- "appels internes pendant le rendu" --> A
    S -. "état de transfert<br/>(pas de double appel)" .-> V
```

| Couche | Levier | Où |
|---|---|---|
| Rendu | SSR à la demande des pages publiques ; pages privées rendues côté client. | `front-pvzf-modding/src/app/app.routes.server.ts` |
| Rendu | Cache de transfert HTTP : les appels faits pendant le SSR ne sont pas rejoués par le navigateur ; clés gardées sur l'origine publique. | `app.config.ts`, [Frontend](../architecture/frontend.md) |
| Hydratation | Le premier rendu client reprend le DOM serveur au lieu de le reconstruire : réponse du cache de transfert appliquée sans céder la main (`firstValueSync`), HTML injecté conservé s'il est identique (`[appInnerHtml]`), surlignage automatique de Prism coupé (`Prism.manual`). | `src/app/services/utils/first-value-sync.ts`, `src/app/directives/inner-html.directive.ts`, `src/app/services/forum/prism-manual.ts` |
| Réseau | Compression des réponses SSR (`compression`, Brotli). | `front-pvzf-modding/src/server.ts` |
| Réseau | Cache HTTP par famille de fichiers : sorties hachées du build `max-age=1 an, immutable` ; catalogues i18n `no-cache` (revalidés par ETag) ; autres assets à nom stable 1 jour + `stale-while-revalidate` 1 semaine ; HTML `private, no-cache`. | `src/app/core/http-cache-policy.ts` |
| Front | Application sans zone (zoneless), composants signal-first en `OnPush`, routes chargées à la demande. | [Frontend](../architecture/frontend.md) |
| Front | GSAP chargé paresseusement ; les animations « reveal » échouent ouvertes (contenu visible si GSAP ne charge pas). | [Design system](../architecture/design-system.md) |
| CSS | Tailwind émis une seule fois, par la feuille globale ; les feuilles de composants le référencent (`@reference "tailwindcss"`) pour `@apply` sans le réémettre dans les `<style>` du SSR. | `src/styles.css`, feuilles `*.css` des composants |
| Images statiques | Dérivés WebP (q80) et AVIF (q50, effort 7, 4:2:0) à paliers de largeur, générés à la main et committés ; `srcset`/`sizes` et dimensions intrinsèques contre le CLS. | `npm run assets:images` (`scripts/generate-image-derivatives.mjs`) |
| Images uploadées | Conversion WebP côté API et vignettes d'avatar à la demande avec cache HTTP conditionnel. | [Backend](../architecture/backend.md) |
| Polices | Auto-hébergées, une police variable par famille et sous-ensemble (latin, latin-ext) partagée par toutes les graisses ; préchargement des trois fichiers latin du premier rendu (Luckiest Guy, Fredoka, Nunito) en `swap` ; JetBrains Mono (code) et Caveat (note) en `optional`, sans échange après le rendu. | `src/fonts.css`, `src/index.html` |
| API | Requêtes fractionnées (`AsSplitQuery`) dès que plusieurs collections sont incluses ; rate limiting par endpoint (protège aussi la capacité). | [Backend](../architecture/backend.md), [Sécurité](../architecture/securite.md) |

## Règles pour ne pas perdre ces gains

Chacune corrige une régression mesurée ; la campagne de mesure ci-dessous la détecte si elle revient.

1. **Données d'une page rendue par le serveur : `firstValueSync`, pas `await firstValueFrom` avant le premier rendu.** Un `await` cède la main : le premier rendu client affiche l'état de chargement, Angular détruit le DOM serveur puis le reconstruit (LCP repoussé de 3 à 5 s en mobile, décalages).
2. **HTML rendu par le serveur : `[appInnerHtml]`, pas `[innerHTML]`.** À l'hydratation, `[innerHTML]` réécrit le sous-arbre même identique. Même sécurité : chaîne assainie par Angular, `SafeHtml` déballé.
3. **Rien de rendu seulement côté client au-dessus du contenu.** Un bloc inséré après coup (sommaire, bannière) pousse la page : le rendre côté serveur à partir des données, et le placer dans le HTML là où il s'affiche (un `order` CSS négatif sur un élément placé plus loin décale la page pendant l'analyse du document).
4. **Feuilles de composants : `@reference "tailwindcss"`**, jamais `@import "tailwindcss"` (préflight, thème et utilitaires recopiés dans chaque composant : 17 à 33 Ko par feuille).
5. **Nouvelle police : une face par graisse pointant sur le fichier variable de la famille**, préchargée et en `swap` seulement si elle sert au premier rendu, sinon `optional`.

## Mesurer

| Outil | Commande | Cible | Détail |
|---|---|---|---|
| Lighthouse CI | `.\test.ps1 -Lighthouse` ou `npm run test:lighthouse` (dans `front-pvzf-modding/`) | build `lighthouse` (optimisations de production) servi en SSR sur `:4000`, **back Development sur `:5050` requis** ; pages `/en`, `/en/about`, `/en/forum`, `/en/tutorial`, `/en/mentions-legales`, 3 passages, navigateur en `en-US` | configuration et budgets : `front-pvzf-modding/.lighthouserc.json`, expliqués dans [`.lighthouserc.README.md`](../../front-pvzf-modding/.lighthouserc.README.md) ; rapports dans `front-pvzf-modding/.lighthouseci/` |
| Campagne de performance | `scripts/perf/seed-content.mjs` puis `scripts/perf/lighthouse-perf.mjs` (dans `front-pvzf-modding/`) | pile Docker de production locale avec un contenu réaliste, toutes les pages types, mobile et desktop | procédure ci-dessous ; rapports dans `front-pvzf-modding/.lighthouse-perf/` (ignoré par git) |
| k6 | `.\test.ps1 -Load`, ou `k6 run load-tests/<scénario>.js` | API (défaut `http://localhost:5050`, `BASE_URL` pour une autre cible non productive) | scénarios `smoke`, `forum-read`, `signalr-notifications` : [`load-tests/README.md`](../../load-tests/README.md) |
| Mémoire des conteneurs | requête Prometheus d'infra-vps sur `container_memory_working_set_bytes` | piles `pvzf-modding-staging` / `pvzf-modding-prod` | voir l'en-tête de `compose.deploy.yaml` |

Exécution détaillée des suites : [Exécution des tests](execution-des-tests.md) et [Testing handbook](tests.md).

### Campagne sur la pile Docker

La campagne mesure ce que sert la production (nginx, SSR de l'image `web-ssr`, API, Postgres) sur un projet Compose jetable, avec un contenu qui ressemble au site réel : mini-cours avec code, images, galerie et comparaison, sujets avec extraits de code, un fil de 36 commentaires avec réponses et réactions, avatars.

1. Démarrer une pile isolée (le `.env` issu de `.env.example` met l'API en Development, ce qui amorce le compte `e2e@local.test`) :

   ```bash
   COMPOSE_PROJECT_NAME=pvzf-perf IMAGE_TAG=perf PVZF_HTTP_PORT=8260 \
   PUBLIC_SITE_URL=http://localhost:8260 SEO_INDEXABLE=true docker compose up -d --build
   ```

   `SEO_INDEXABLE=true` aligne le SEO sur la production (sinon toutes les pages sont `noindex` et la catégorie SEO chute).

2. Donner les rôles et comptes dont le contenu a besoin. L'API n'expose aucun raccourci : promotion et vérification se font en SQL sur la base jetable. Créer d'abord `c1@local.test` et `c2@local.test` par l'inscription du site (ou `POST /api/auth/register`), puis :

   ```bash
   docker compose -p pvzf-perf exec postgres psql -U pvzf_modding -d pvzf_modding -c \
     "UPDATE \"Users\" SET \"Role\" = 'ADMIN' WHERE \"Email\" = 'e2e@local.test';
      UPDATE \"Users\" SET \"IsVerified\" = true, \"IsPublic\" = true WHERE \"Email\" IN ('c1@local.test', 'c2@local.test');"
   ```

3. Créer le contenu (base vierge : le script n'est pas idempotent) ; il écrit sur stdout les pages à mesurer :

   ```bash
   cd front-pvzf-modding
   mkdir -p .lighthouse-perf
   node scripts/perf/seed-content.mjs --base http://localhost:8260 \
     --commenters c1@local.test,c2@local.test > .lighthouse-perf/pages.json
   ```

4. Mesurer (7 pages, mobile et desktop, 3 passes, environ 20 minutes) :

   ```bash
   node scripts/perf/lighthouse-perf.mjs --base http://localhost:8260 \
     --pages .lighthouse-perf/pages.json --runs 3 --out .lighthouse-perf/<libellé>
   ```

   Sortie : tableau Markdown (score et passes, a11y / bonnes pratiques / SEO, FCP, LCP, TBT, CLS, octets transférés, requêtes), `summary.json` et le rapport JSON médian de chaque page et profil, à ouvrir dans le [Lighthouse Viewer](https://googlechrome.github.io/lighthouse/viewer/).

5. Nettoyer : `docker compose -p pvzf-perf down -v`, puis `docker image rm pvzf-modding/api:perf pvzf-modding/web-ssr:perf pvzf-modding/nginx:perf`.

**Conventions de mesure.**

- Profil mobile : réglages par défaut de Lighthouse (Moto G Power, 4G lente simulée, CPU ×4) ; desktop : configuration desktop officielle. Throttling simulé (Lantern) : les résultats se comparent entre machines, pas les millisecondes réelles.
- Médiane de 3 passes par l'heuristique de Lighthouse (`computeMedianRun`, passe la plus proche de la médiane FCP et TTI). Les quatre catégories sont mesurées pour détecter toute régression d'accessibilité, de bonnes pratiques ou de SEO.
- Navigateur en `en-US` (`--lang`) : le hub et le forum filtrent sur la langue du navigateur ; en `fr`, le client rechargeait une liste vide et mesurait une autre page.
- INP n'est pas mesurable en navigation simulée ; TBT en est l'indicateur de laboratoire.
- Les temps de l'API de cette pile ne sont pas ceux de la production (environnement Development, journaux EF en Debug) : la campagne compare le front, pas les temps serveur.

## Budgets et seuils

| Mesure | Seuil | Niveau |
|---|---|---|
| Lighthouse performance (médiane) | ≥ 0,90 | erreur |
| Lighthouse accessibilité, bonnes pratiques, SEO | = 1 | erreur |
| LCP / CLS | ≤ 2 500 ms / ≤ 0,1 | erreur |
| TBT | ≤ 300 ms | avertissement (dépend du CPU de la machine qui mesure) |
| Octets transférés : JS / CSS / polices / HTML / total | ≤ 280 / 30 / 200 / 40 / 650 Kio | erreur |
| Budgets du build (`angular.json`) | bundle initial ≤ 850 ko (avertissement) / 1 Mo (erreur), non compressé ; mesuré 760 ko | build |
| k6 | SLO définis dans `load-tests/lib/config.js` | une ligne `THRESHOLD ... breached` et un code de sortie non nul signalent un SLO manqué |

Valeurs mesurées et marges : [`.lighthouserc.README.md`](../../front-pvzf-modding/.lighthouserc.README.md).

## Résultats de la campagne de décembre 2026

Campagne sur la pile Docker (procédure ci-dessus), même contenu avant et après, médiane de 3 passes. Avant : base `cee2b8b` ; après : branche `perf/lighthouse`. Scores Lighthouse sur 100, LCP en secondes, octets transférés en Kio.

| Page | Profil | Perf | LCP (s) | CLS | TBT (ms) | Ko transférés | A11y/BP/SEO |
|---|---|---|---|---|---|---|---|
| Accueil `/en` | mobile | 100 → **100** | 1,4 → 1,4 | 0,000 → 0,000 | 51 → 90 | 606 → 546 | 100/100/100 → 100/100/100 |
|  | desktop | 100 → **100** | 0,3 → 0,3 | 0,009 → 0,000 | 0 → 0 | 579 → 519 | 100/100/100 → 100/100/100 |
| Hub tutoriel | mobile | 99 → **99** | 0,9 → 0,9 | 0,000 → 0,000 | 128 → 113 | 573 → 485 | 96/100/100 → 100/100/100 |
|  | desktop | 99 → **100** | 0,2 → 0,3 | 0,078 → 0,000 | 14 → 0 | 561 → 472 | 96/100/100 → 100/100/100 |
| Module | mobile | 80 → **100** | 4,8 → 0,9 | 0,000 → 0,000 | 181 → 68 | 577 → 520 | 96/100/100 → 100/100/100 |
|  | desktop | 99 → **100** | 1,0 → 0,3 | 0,000 → 0,000 | 0 → 0 | 564 → 507 | 96/100/100 → 100/100/100 |
| Leçon riche | mobile | 89 → **98** | 0,9 → 0,9 | 0,174 → 0,000 | 181 → 160 | 1480 → 874 | 95/96/100 → 100/100/100 |
|  | desktop | 100 → **100** | 0,3 → 0,2 | 0,001 → 0,000 | 0 → 0 | 1496 → 1430 | 95/96/100 → 100/100/100 |
| Liste du forum | mobile | 97 → **99** | 0,9 → 0,9 | 0,000 → 0,000 | 187 → 139 | 618 → 518 | 100/100/100 → 100/100/100 |
|  | desktop | 100 → **100** | 0,2 → 0,2 | 0,000 → 0,000 | 0 → 0 | 607 → 507 | 100/100/100 → 100/100/100 |
| Sujet + 36 commentaires | mobile | 65 → **96** | 5,8 → 0,9 | 0,000 → 0,000 | 518 → 211 | 708 → 617 | 100/100/100 → 100/100/100 |
|  | desktop | 98 → **100** | 0,3 → 0,2 | 0,095 → 0,000 | 29 → 6 | 740 → 665 | 100/100/100 → 100/100/100 |
| Mentions légales | mobile | 100 → **100** | 0,9 → 0,9 | 0,000 → 0,000 | 58 → 30 | 481 → 412 | 100/100/100 → 100/100/100 |
|  | desktop | 100 → **100** | 0,3 → 0,2 | 0,000 → 0,000 | 0 → 0 | 478 → 409 | 100/100/100 → 100/100/100 |

Ce qui a déplacé les chiffres :

- **Module et sujet en mobile (LCP 4,8 s et 5,8 s → 0,9 s).** Le premier rendu client affichait l'état de chargement : Angular détruisait le DOM serveur puis le reconstruisait, et le contenu reconstruit devenait un nouvel élément LCP. Les blocs de code étaient en plus recolorés par Prism et le HTML injecté réécrit. Le TBT du sujet passe de 518 à 211 ms.
- **Leçon (CLS 0,174 → 0, 1 480 → 874 Kio en mobile).** Le sommaire, construit après coup dans le navigateur, s'insérait au-dessus de l'article ; l'échange de la police de code recomposait un paragraphe. La reconstruction de la page faisait aussi charger les images de la galerie placées sous la ligne de flottaison, malgré `loading="lazy"`.
- **Poids de chaque page (−60 à −100 Kio).** Polices dédoublonnées (−51 à −60 Kio : 218 → 167 Kio sur l'accueil) ; Tailwind retiré des `<style>` de composants (HTML de 24 → 17 Kio sur l'accueil, 35 → 24 Kio sur le sujet, après compression).
- **Accessibilité et bonnes pratiques (95-96 → 100).** `aria-label` sur des `<span>` sans rôle, titres d'encadré et d'états vide ou d'erreur qui sautaient des niveaux, sprites étirés hors de leur ratio.
- **HTML identique au navigateur.** Les liens externes reçoivent `target` et `rel` dès markdown-it : posés seulement côté navigateur, ils faisaient reconstruire tout corps contenant un lien.
- **API.** L'avertissement EF 20504 (plusieurs collections incluses en une requête) relevé sur la mise à jour de sujet et l'import de module n'apparaît plus. Les index Postgres couvrent les filtres et tris des pages mesurées (clés étrangères, `(TopicId, CreatedAt)`, `(Status, LastActivityAt)`, `(LessonId, Order)`, slugs) ; à ce volume (30 sujets), les plans d'exécution ne sont pas représentatifs et n'ont pas été comparés.

## Limites de ressources en production

Posées par `compose.deploy.yaml` (valeurs de départ, à recaler à environ deux fois le pic observé sur une semaine) :

| Service | Mémoire | PID |
|---|---|---|
| postgres | 512 Mo | 256 |
| migrate | 384 Mo | 128 |
| api | 768 Mo | 256 |
| web-ssr | 512 Mo (tas Node plafonné à 384 Mo par `NODE_OPTIONS`) | 128 |
| nginx | 128 Mo | 128 |

## Pistes restantes

Estimations sur les mesures ci-dessus ; aucune n'est nécessaire pour tenir les budgets.

| Piste | Gain estimé | Coût |
|---|---|---|
| `app-select` (sélecteur de langue de la barre de navigation) embarque CDK Overlay et `@angular/forms` dans le bundle initial : 137 Kio non compressés sur 663 Kio pour `main`. Charger l'overlay à l'ouverture, ou un `<select>` natif dans la barre. | −30 à −35 Kio Brotli sur chaque page, TBT mobile −40 à −80 ms (+1 à 3 points sur le sujet et la leçon) | moyen : composant partagé, couvert par `e2e/select.spec.ts` |
| Catalogue i18n chargé en entier sur chaque page (114 Kio, 31 Kio Brotli), clés d'administration comprises. Le découper par zone (public, compte, administration). | −10 à −15 Kio Brotli et moins d'analyse JSON | moyen : loader ngx-translate et synchronisation back / front des clés |
| Navigateur dans une autre langue que l'URL : `LanguageService.init` charge le catalogue du navigateur, puis la garde de langue celui de l'URL. Initialiser directement sur la langue de l'URL. | −31 Kio Brotli et une requête au premier chargement pour ces visiteurs | faible |
| Hub tutoriel : 1 + N appels API pendant le SSR (liste, puis le détail de chaque module). Un endpoint agrégé. | TTFB du hub, proportionnel au nombre de modules | faible côté API |
| Réponses JSON de l'API non compressées (nginx sans `gzip`, edge Caddy sans `encode`) ; statiques compressés à la volée par Node. `gzip`/`encode` pour `/api`, fichiers précompressés servis par nginx. | −70 à −80 % sur les appels API faits par le navigateur (pagination, actions) ; CPU de `web-ssr` sous charge | faible, côté infra |

Dernière vérification : commit `eeb2e1b`.

---

[Documentation](../README.md) · [Tests](tests.md) · [Frontend](../architecture/frontend.md) · [Déploiement](../exploitation/deploiement.md)
