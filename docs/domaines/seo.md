[Documentation](../README.md) › SEO

# SEO

*Public : développeurs front/back et opérateurs. Lecture : ~12 min.*

---

Le SEO repose sur le rendu serveur (SSR) d'Angular, piloté par `front-pvzf-modding/src/server.ts`. Le back ne fournit qu'un inventaire des contenus publiés. L'indexation est **fermée par défaut** et n'est ouverte qu'en production.

## Sommaire

- [Vue d'ensemble](#vue-densemble)
- [Stratégie de rendu](#stratégie-de-rendu)
- [Indexabilité par environnement](#indexabilité-par-environnement)
- [robots.txt](#robotstxt)
- [Sitemaps](#sitemaps)
- [hreflang et canonical](#hreflang-et-canonical)
- [Codes HTTP réels](#codes-http-réels)
- [JSON-LD](#json-ld)
- [Open Graph et Twitter](#open-graph-et-twitter)
- [Pagination crawlable](#pagination-crawlable)
- [API désindexée](#api-désindexée)
- [Vérifier en pratique](#vérifier-en-pratique)
- [Pièges](#pièges)

## Vue d'ensemble

```mermaid
sequenceDiagram
    participant C as "Crawler"
    participant N as "nginx / edge"
    participant S as "SSR Node (server.ts)"
    participant A as "API .NET"
    C->>N: "GET /fr/forum"
    N->>S: "proxy"
    S->>A: "données de la page (rendu Angular)"
    A-->>S: "JSON"
    S-->>C: "HTML + meta robots + X-Robots-Tag + JSON-LD + CSP (nonce)"
    C->>S: "GET /sitemap.xml"
    S->>A: "GET /api/seo/sitemap-inventory (cache 1 h)"
    A-->>S: "slugs, langues, dates"
    S-->>C: "index de sitemaps (un fichier par langue)"
```

| Responsabilité | Où |
|---|---|
| Stratégie de rendu par route | `front-pvzf-modding/src/app/app.routes.server.ts` |
| Données SEO des routes (titre, description, robots, sitemap) | `src/app/routes/seo.ts`, `src/app/app.routes.ts` |
| Titre, description, canonical, hreflang, OG, Twitter, JSON-LD | `src/app/app.ts`, `src/app/services/meta/meta.service.ts`, `content-seo.service.ts` |
| Indexabilité du site (jeton `SEO_INDEXABLE`) | `src/app/site.config.ts` |
| Statut HTTP de la réponse SSR | `src/app/services/meta/response-status.service.ts` |
| Règles HTTP pures (redirections, `X-Robots-Tag`, `<html>`) | `src/app/services/meta/seo-http.ts` |
| robots.txt, sitemaps, manifest | `src/app/services/meta/sitemap.service.ts` + routes Express de `src/server.ts` |
| Inventaire des contenus publiés | `back-pvzf-modding/Infrastructure/Services/Application/Seo/SeoInventoryService.cs`, `API Layer/Controllers/Seo/SeoController.cs` |

## Stratégie de rendu

`app.routes.server.ts` déclare deux modes, sans prerender (toutes les pages publiques sont préfixées par `/:lang` sur 8 langues et leur contenu est dynamique) :

| Mode | Routes | Raison |
|---|---|---|
| `RenderMode.Client` | Flux d'authentification à jeton (`check-email`, `verify`, `send-reset-password`, `reset`), profil et profil public, amis, notifications, messagerie, éditeurs (forum, modules, mini-cours, import), retours et historique de don, `admin/**` | Pages privées ou dépendantes de la session : aucune valeur SEO |
| `RenderMode.Server` (fallback `**`) | Toutes les autres pages publiques, contenu réel compris (modules, mini-cours, sujets) | Sans rendu serveur, les crawlers ne voient ni contenu, ni titres, ni meta, ni JSON-LD par langue |

Une page rendue côté client est servie comme coquille HTML sans `ng-server-context` ; `server.ts` la détecte (`isClientRenderedShell`) et lui pose toujours `X-Robots-Tag: noindex, nofollow`.

Le serveur normalise aussi `<html>` (`stampHtmlRoot`) : `lang` et `dir` de la langue de l'URL, et `data-seo-indexable` (reflet de l'indexabilité, lu par le navigateur pour que la navigation client ne réécrive pas un `index`).

## Indexabilité par environnement

Source unique : la variable `SEO_INDEXABLE` du fichier d'environnement du stack, transmise au conteneur front sous le nom `PVZF_SEO_INDEXABLE` (`compose.yaml`, défaut `false`). Résolution dans `resolveSeoIndexable()` :

1. `PVZF_SEO_INDEXABLE` vaut `true` (insensible à la casse) : indexable.
2. Vaut `false` : non indexable.
3. Absente ou autre valeur : défaut du build (`environment.seoIndexable`). L'image Docker (`environment.docker.ts`) est à `false` ; seuls les builds `prod` et `lighthouse` sont à `true`.

| Environnement | `SEO_INDEXABLE` | Meta robots | `X-Robots-Tag` | `robots.txt` | Sitemap annoncé |
|---|---|---|---|---|---|
| Local (`.env.example`) | `false` | `noindex, nofollow` partout | `noindex, nofollow` sur toute réponse | `Disallow: /` | Non |
| Staging (`.env.staging.example`) | `false` | idem | idem | idem | Non |
| Production (`.env.prod.example`) | `true` | `index, follow` sur les pages publiques, `noindex, nofollow` sur les pages exclues | Présent seulement pour les pages `noindex` | Ouvert + sections privées interdites | Oui |

Mécanismes :

- **Meta robots** : `MetaService.updateRobots()` force `noindex, nofollow` quand le site n'est pas indexable, quelle que soit la directive demandée par la route.
- **`X-Robots-Tag`** : hors production, middleware global (toute réponse du SSR). En production, `robotsHeaderFor()` reflète la meta robots de la page rendue uniquement si elle est `noindex`, et pose `noindex` sur toute coquille client.
- **Directive par route** : `seo(titleKey, descriptionKey, path, { indexable })` produit `index, follow` ou `noindex, nofollow`. Les pages publiques non indexables sont : connexion, inscription, recherche, dons, retours de don, 404.

> [!WARNING]
> Oublier `SEO_INDEXABLE=true` en production désindexe le site entier. Le défaut est volontairement sûr (non indexable), jamais l'inverse. La variable est documentée dans [DEVOPS-SECRETS](../DEVOPS-SECRETS.md) et listée dans [variables d'environnement](../demarrage/variables-environnement.md).

## robots.txt

Généré dynamiquement par `buildRobotsTxt()` (cache public 1 h).

- **Non indexable** : `User-agent: *` / `Disallow: /`, sans ligne `Sitemap`.
- **Indexable** : `Allow: /`, puis `Disallow` des espaces authentifiés et flux à jeton (`/*/admin`, `/*/messages`, `/*/profil`, `/*/friend`, `/*/notifications`, `/*/check-email`, `/*/verify`, `/*/reset`, `/*/send-reset-password`, `/*/forum/new`, `/*/tutorial/import`, `/*/donation/success|cancel|history`, `/*/*/edit$`, `/*/*/new$`), et `Sitemap: <origine>/sitemap.xml`.

Les pages publiques `noindex` (connexion, inscription, recherche, don, 404) **ne sont volontairement pas** dans les `Disallow` : un `Disallow` empêcherait le crawler de lire leur directive `noindex` et l'URL pourrait être indexée sans contenu si elle est liée.

## Sitemaps

| URL | Contenu | Générateur |
|---|---|---|
| `/sitemap.xml` | Index : un `<sitemap>` par fichier enfant | `buildSitemapIndexXml()` |
| `/sitemaps/<langue>-<n>.xml` | URLs d'une langue, tranches de 10 000 (`en-1`, `en-2`...) | `buildSitemapXml()` |
| `/sitemap.css` | Feuille de style (lisibilité dans les navigateurs sans visualiseur XML) | statique (`public/`) |

Construction (`getSitemapFiles()` dans `server.ts`) :

1. Le SSR appelle `GET {PVZF_API_ORIGIN}/api/seo/sitemap-inventory` (timeout 5 s). L'endpoint est public, limité à 30 requêtes/minute, `ResponseCache` 600 s.
2. Pages statiques : parcours **statique** de l'arbre `routes` (routes `indexable` sans paramètre, sans `redirectTo`, sans `**`) multiplié par les 8 langues, chacune avec `changefreq` et `priority` issus des données de route.
3. Contenu publié : une URL par module, mini-cours et sujet, dans sa propre langue (slug réel).
4. Répartition par langue (ordre du registre), découpe en tranches de `SITEMAP_MAX_URLS = 10 000` (marge sur la limite de 50 000 URLs / 50 Mo, chaque URL portant jusqu'à 9 alternates).
5. Cache mémoire 1 h ; en cas d'échec de l'inventaire, le dernier jeu connu est resservi, sinon **503** (`Retry-After: 300`, `Cache-Control: no-store`) : un sitemap amputé de tout son contenu ne doit pas passer pour l'état du site. Un nom de sitemap inconnu renvoie 404.

Contenu de l'inventaire (`SeoInventoryService`) : règle de visibilité d'un anonyme (`ContentVisibility.*(ContentViewer.Anonymous)`), donc aucun brouillon ni contenu archivé, sujets supprimés ou masqués exclus. Trois requêtes séparées concaténées en mémoire, pour éviter le piège de traduction EF/Npgsql des `Concat`/`UNION`.

**`lastmod`** : jamais inventé, émis seulement s'il est connu.

| Type | `lastmod` = dernière modification visible de la page |
|---|---|
| Module | max(module, mini-cours publiés du module) |
| Mini-cours | sa date de mise à jour (ou de création) |
| Sujet | max(sujet, commentaires visibles) ; les votes ne comptent pas |
| Hubs `forum` et `tutorial` | contenu listé le plus récent dans la langue |
| Autres pages statiques | aucun `lastmod` |

Priorités et fréquences du contenu : modules et mini-cours `0.7` / `weekly`, sujets `0.6` / `weekly`. Les entrées portent leurs alternates hreflang (voir ci-dessous).

## hreflang et canonical

- **Pages statiques** : canonical = URL localisée sans paramètre (`/<lang>/<chemin>`) ; alternates pour les 8 langues plus `x-default` (langue par défaut `en`). Posés par `App` à chaque navigation, côté serveur comme client.
- **Contenu traduit** (module, mini-cours, sujet) : posés par `ContentSeoService.apply()` avec les **vrais slugs par langue** du groupe de traductions (`TranslationGroupId`) ; réciproques (la page se référence elle-même) ; `x-default` pointe la variante en langue par défaut si elle existe ; aucun alternate pour un contenu sans traduction. Jamais de substitution naïve du préfixe de langue. Les modules sont mono-langue autonomes (pas de groupe). Voir [i18n](i18n.md).
- **Page exclue de l'index** (privée, 404, brouillon, archivé, masqué) : canonical, alternates, `og:url` et JSON-LD retirés.
- **Redirections normalisantes** (`server.ts`, un seul saut) :

| Requête | Réponse |
|---|---|
| Chemin localisé non canonique (`/EN/forum`, `/zh/forum`, `/fr/forum/`, slash doublé) | 301 vers la forme canonique, query conservée |
| Fichier absent hors préfixe de langue (extension) | 404 direct, sans rendu |
| Chemin sans langue (`/`, `/forum`) | 302 vers `/<lang>/...` selon `Accept-Language`, avec `Vary: Accept-Language` |

## Codes HTTP réels

Le statut est posé par `ResponseStatusService` via `RESPONSE_INIT` d'Angular SSR, après stabilisation de l'application (appels HTTP compris), donc émis au bon moment. Sans effet dans le navigateur.

| Situation | Statut | Où |
|---|---|---|
| Chemin inconnu sous une langue valide | 404 + page localisée `noindex` (jamais de redirection vers l'accueil) | `NotFoundComponent` (route `**` sous `:lang`) |
| Module, mini-cours ou sujet introuvable | 404 | `ContentSeoService.applyNotFound()` |
| Page de liste du forum hors plage (`?page=N` sans sujet) | 404 | `TopicListComponent` |
| API indisponible pour un contenu | 503 | `ContentSeoService.applyUnavailable()` |
| Liste du forum ne charge pas | 503 | `TopicListComponent` |
| Cursus (modules) vide faute de chargement | 503 | `CurriculumComponent` |
| Sitemap sans inventaire ni cache | 503 + `Retry-After: 300` | `server.ts` |
| Hôte non autorisé (anti-SSRF Angular 22) | 400 | `allowedHosts` ; voir [déploiement](../exploitation/deploiement.md) |

Dans tous ces cas, `neutralize()` pose `noindex, nofollow` et retire canonical, alternates et JSON-LD : un 503 ou un 404 n'est jamais indexé.

## JSON-LD

Scripts `application/ld+json` identifiés (`data-seo-jsonld`), rendus côté serveur ; `<` est échappé (`<`) contre toute fermeture de balise via contenu utilisateur. Purge à chaque changement de page.

| Page | Types |
|---|---|
| Accueil | `WebSite` (avec `SearchAction` vers `/<lang>/search?q=`), `Organization` |
| Module | `Course` (`provider` = organisation du site, `hasPart` = mini-cours en `LearningResource`) + `BreadcrumbList` |
| Mini-cours | `TechArticle` (`timeRequired`, `educationalLevel` Beginner/Intermediate/Advanced, `isPartOf` = `Course` du module via `@id`) + `BreadcrumbList` |
| Sujet du forum | `DiscussionForumPosting` (`text` borné à 5 000 caractères, `interactionStatistic` `ViewAction`) + `BreadcrumbList` |
| Liste du forum | `BreadcrumbList` + `ItemList` |
| Cursus | `BreadcrumbList` + `ItemList` |
| Profil public | `ProfilePage` / `Person` (page rendue côté client, `noindex`) |

L'organisation éditrice est une ancre partagée (`/#organization`) pour un graphe cohérent entre pages.

## Open Graph et Twitter

Posés sur chaque page par `App` (repli) puis affinés par `ContentSeoService` pour les contenus : `og:title`, `og:description`, `og:url`, `og:type` (`website`, `article` pour les contenus), `og:site_name`, `og:locale` + `og:locale:alternate`, `og:image` (+ `:alt`, dimensions pour l'image par défaut), `twitter:title`, `twitter:description`, `twitter:card`, `twitter:image` (+ `:alt`).

- **Image de contenu** (première image markdown du contenu, en URL absolue `https` ou chemin du site) : carte `summary_large_image`.
- **Défaut** : logo carré `assets/pvzf/fusion-logo.png` (1254 x 1254, PNG : les scrapers ne supportent pas le SVG), carte `summary` pour éviter un recadrage 2:1.
- `twitter:site` / `twitter:creator` ne sont émis que si les handles de `site.config.ts` sont renseignés (vides aujourd'hui).
- Locales OG : table `OG_LOCALES` (`zh_CN`, `en_US`, `es_ES`, `fr_FR`, `vi_VN`, `ja_JP`, `ko_KR`, `uk_UA`).
- Descriptions : textes i18n (`seo.*`, clés synchronisées dans les 8 catalogues) ; pour un contenu, description nettoyée du markdown et tronquée à ~160 caractères.

## Pagination crawlable

La liste du forum reflète la page dans l'URL (`/<lang>/forum?page=N`, pas de paramètre en page 1) et le composant `app-pagination` est en **mode lien** (`pageParam`) : chaque page est un `<a href="?page=N">` suivi par les robots, la navigation passe par le routeur.

Pages 2 et suivantes : canonical propre `?page=N`, titre distinct (`seo.pagination.page`), pas d'alternates (les listes par langue ne sont pas des traductions). Page hors plage : 404 + `noindex`.

## API désindexée

Le nginx du stack (`docker/nginx/conf.d/default.conf`) ajoute `X-Robots-Tag: noindex` sur toutes les réponses de l'API. L'exploration reste permise (le rendu des pages par les moteurs en a besoin), seule l'indexation des réponses JSON est exclue. Les `/uploads/` ne portent pas cet en-tête (images indexables).

## Vérifier en pratique

Remplacer `$SITE` par l'origine publique de l'environnement.

```bash
# Indexabilité : en-tête + meta (staging : noindex partout ; prod : pas d'en-tête sur une page publique)
curl -sI "$SITE/fr/forum" | grep -i -E "^HTTP|x-robots-tag"
curl -s  "$SITE/fr/forum" | grep -o '<meta name="robots"[^>]*>'

# robots.txt : "Disallow: /" hors production, Allow + Sitemap en production
curl -s "$SITE/robots.txt"

# Index et un sitemap enfant
curl -s "$SITE/sitemap.xml"
curl -s "$SITE/sitemaps/fr-1.xml" | head -40

# Codes HTTP réels
curl -s -o /dev/null -w "%{http_code}\n" "$SITE/fr/page-inexistante"        # 404
curl -s -o /dev/null -w "%{http_code}\n" "$SITE/fr/forum?page=9999"         # 404
curl -s -o /dev/null -w "%{http_code} %{redirect_url}\n" "$SITE/EN/forum"   # 301 /en/forum
curl -s -o /dev/null -w "%{http_code} %{redirect_url}\n" -H "Accept-Language: ja" "$SITE/forum"  # 302 /ja/forum

# API désindexée
curl -sI "$SITE/api/seo/sitemap-inventory" | grep -i x-robots-tag

# hreflang, canonical et JSON-LD d'une page
curl -s "$SITE/fr/tutorial" | grep -o -E '<link rel="(canonical|alternate)"[^>]*>|<script type="application/ld\+json"[^>]*>'
```

Compléments : outil de test des résultats enrichis et inspecteur d'URL de la Search Console pour la validation JSON-LD ; les tests unitaires couvrent `sitemap.service`, `seo-http`, `meta.service`, `response-status.service` et `SeoInventoryService` (cf. [tests](../qualite/tests.md)).

## Pièges

- **Sitemap : arbre de routes statique.** `server.ts` parcourt l'arbre `routes` sans résoudre les `loadChildren`. Les données SEO d'un chemin indexable doivent rester portées par la route déclarée dans `app.routes.ts` (wrappers lazy inclus), pas par les routes enfants chargées à la demande.
- **Une nouvelle page publique** : choisir `indexable` explicitement via `seo(...)` ; une page privée doit aussi rejoindre `clientOnlyPaths` et, si besoin, `ROBOTS_DISALLOWED`.
- **Une nouvelle langue** : à ajouter dans le registre front et back, `OG_LOCALES` et les catalogues `seo.*` (voir [i18n](i18n.md)) ; le sitemap suit automatiquement `SUPPORTED_LANGUAGES`.
- **Cache du sitemap** : 1 h côté SSR plus 10 min côté API ; un contenu publié n'apparaît pas immédiatement.
- **Staging** : ne jamais y poser `SEO_INDEXABLE=true` (contenu dupliqué avec la production).
- **Hôtes** : le SSR renvoie 400 pour tout `Host` hors liste (`PVZF_SITE_URL`, loopback, `NG_ALLOWED_HOSTS`) ; une sonde d'indexation doit viser un domaine déclaré.
- **`og:url` / canonical** reposent sur `PVZF_SITE_URL` (origine publique) : une valeur erronée produit des canonicals vers le mauvais domaine.

---

Pages liées : [Frontend](../architecture/frontend.md) · [Backend](../architecture/backend.md) · [Sécurité](../architecture/securite.md) · [Internationalisation](i18n.md) · [Déploiement](../exploitation/deploiement.md) · [Variables d'environnement](../demarrage/variables-environnement.md) · [Performance](../qualite/performance.md)
