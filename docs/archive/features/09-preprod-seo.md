# 09 · Mise en place du SEO

> Phase 2 — Pré-prod · Dépend de : [01](01-upload-images-forum-tuto.md), [02](02-sharp-formats-alternatifs-seo.md), [06](06-tutoriels-multilingues.md), [07](07-preprod-mentions-legales.md) · Débloque : [12 Lighthouse](12-test-accessibilite-e2e-lighthouse.md)

## Objectif

Mettre en place le **SEO complet** : balises meta dynamiques, Open Graph/Twitter cards, `hreflang` multilingue, données structurées, sitemap et robots, rendu SSR exploité.

## État existant (audit du 09/06/2026)

Langues cibles : `zh-Hans, en, es, fr, vi, ja, ko, uk` (défaut `en`).

**Déjà bon :**
- Architecture d'URL propre `/:lang/...` (`LangShellComponent`), alias `zh-*` → `zh-Hans`, `canonicalLanguage` robuste.
- `hreflang` **réciproques + `x-default`** générés pour les **pages statiques indexables**, côté client (`app.ts`) **et** serveur (`server.ts` + `sitemap.service.buildSeoHead`).
- `sitemap.xml` multilingue (une entrée par couple route×langue) avec annotations `xhtml:link rel="alternate" hreflang"` par URL (recommandation Google) ; `robots.txt` + `site.webmanifest` servis.
- `<html lang>` réécrit côté serveur selon l'URL ; canonical **propre par langue** (pas de canonical cross-langue) ; redirection racine `/` SEO-safe.

**(!) Bloquants pour l'indexation par langue (voir section dédiée ci-dessous) :** SSR rendu en mode **Client** (crawlers voient une coquille vide), titres/descriptions **non traduits** (chaînes FR figées dans le helper `seo()`), **contenu réel** (modules, leçons, topics) marqué `indexable: false`, `hreflang`/canonical des **contenus traduits** non gérés, **JSON-LD absent**, `og:locale`/Twitter card non posés.

## Dépendances

- **Amont** : 01/02 (images + alt + `og:image`), 06 (multilingue → `hreflang`), 07 (pages légales dans le sitemap/footer).
- **Aval** : feature 12 (Lighthouse SEO + perf).

## Étapes principales

1. **Meta par page** : titre + description uniques et pertinents (forum, tuto, profils publics), pilotés par `meta.service`.
2. **Open Graph / Twitter** : `og:title`, `og:description`, `og:image` (image optimisée feature 02), `og:locale`, `twitter:card`.
3. **hreflang** : pour chaque page traduite, balises `rel="alternate" hreflang` à partir des `TranslationGroupId` (feature 06) + `x-default`.
4. **Données structurées (JSON-LD)** : `Article`/`TechArticle` pour les tutos, `QAPage`/`DiscussionForumPosting` pour le forum, `BreadcrumbList`.
5. **Sitemap** : `sitemap.xml` dynamique (modules, leçons par langue, topics) via `sitemap.service` ; `robots.txt`.
6. **Canonical** : URL canonique par page, gestion des préfixes de langue.
7. **SSR** : vérifier que meta + JSON-LD sont rendus côté serveur (pas seulement au runtime client).
8. **Perf SEO** : lazy-loading images, `loading="lazy"`, dimensions explicites (CLS).

## Indexation multilingue — section CRITIQUE (vérifié + à corriger)

Objectif : qu'un utilisateur cherchant **dans sa langue** (ex. un sinophone en chinois) **tombe sur la bonne version localisée** de nos pages. L'audit montre que ce n'est **pas** le cas aujourd'hui. Bloquants priorisés :

1. **[rouge] Activer le SSR/prerender (bloquant n°1).** `app.routes.server.ts` est en `RenderMode.Client` → les crawlers reçoivent `<app-root></app-root>` vide : ni contenu, ni titres/descriptions/OG/JSON-LD par langue. Passer les pages indexables et le contenu en `Server` (ou `Prerender` pour le statique). Sans ça, **rien** d'autre dans cette liste n'est réellement vu par Google.

2. **[rouge] Traduire les `<title>` et `<meta description>` par langue.** Aujourd'hui `app.ts` lit des chaînes **codées en dur en français** (helper `seo()` dans `app.routes.ts`), servies telles quelles sur `/zh-Hans/...`, `/ja/...`, etc. → un sinophone reçoit un titre/description en français. Faire passer titre + description par **ngx-translate** (clés par page, traduites dans les 8 langues), rendues côté serveur selon la langue de l'URL. C'est **le** point qui conditionne la visibilité par langue.

3. **[rouge] Rendre le contenu réel indexable.** `tutorial/module/:slug`, `tutorial/lecon/:slug`, `forum/:slug` sont en `indexable: false` → exclus du sitemap **et** des hreflang. Le cœur du site (tutos, sujets forum) est **invisible** pour Google, toutes langues confondues. Les passer en indexable (sauf brouillons/privé) et les ajouter au sitemap.

4. **[rouge] `hreflang` + canonical des contenus traduits via `TranslationGroupId`.** Les traductions ont des **slugs/URLs différents** par langue ; la substitution naïve du préfixe `/:lang` sur un slug identique est fausse. Chaque page de contenu doit : appeler `MetaService` (aucun composant détail ne le fait aujourd'hui), poser son **canonical propre**, et des `hreflang` **réciproques** pointant les **vraies URLs** des versions du même `TranslationGroupId` (modules/leçons) ou du groupe de langue (topics) + `x-default`. Si une traduction n'existe pas, ne pas fabriquer d'alternate vers une page inexistante.

5. **[jaune] JSON-LD avec `inLanguage`.** Ajouter `TechArticle`/`Article` (tutos), `QAPage`/`DiscussionForumPosting` (forum), `BreadcrumbList`, chacun avec **`inLanguage`** = la langue de la page, rendus côté serveur.

6. **[jaune] `og:locale` + `og:locale:alternate` + Twitter card.** Poser `og:locale` = langue courante, `og:locale:alternate` pour les autres, et **appeler** les méthodes Twitter de `MetaService` (actuellement mortes). Corriger `og:image` (aujourd'hui `/favicon.svg` → vraie image de partage optimisée, feature 02).

7. **[jaune] `index.html` statique localisé/cohérent.** Le `index.html` sert un titre/description/OG **en anglais uniquement**, incohérent avec le `<html lang>` réécrit — à neutraliser/écraser systématiquement par le SSR pour toutes les langues.

8. **[vert] Sitemap dynamique par langue.** Étendre `sitemap.service` pour inclure modules/leçons/topics **par langue** (le service exclut aujourd'hui tout chemin avec `:`), en conservant les annotations `xhtml:link hreflang` déjà en place. Idéalement alimenté par un endpoint d'inventaire backend (slugs publiés par langue).

9. **[vert] Canonical sans paramètres** pour forum/recherche (tri/pagination) afin d'éviter la duplication d'URL paramétrées.

> **Validation multilingue** : après implémentation, tester chaque type de page **dans ≥ 3 langues** (dont une non-latine, ex. `zh-Hans`/`ja`) avec un crawler/inspection d'URL : titre+description traduits, `<html lang>` correct, `hreflang` réciproques présents, canonical propre, JSON-LD `inLanguage`, et **rendu côté serveur** (désactiver JS et vérifier que tout est présent).

## Fichiers impactés

- `front/src/app/app.routes.server.ts` (passer en `Server`/`Prerender`) + `server.ts` (`injectSeo`)
- `front/src/app/app.ts` (poser titre/description **traduits**, OG/locale, Twitter, hreflang par contenu)
- `front/src/app/app.routes.ts` (helper `seo()` : remplacer les chaînes FR figées par des clés i18n ; passer le contenu en `indexable`)
- `front/src/app/services/meta/` (`meta.service` : `og:locale`, Twitter, JSON-LD ; `sitemap.service` : routes dynamiques par langue)
- Composants de page **détail** (forum/tutorial/module/leçon) : appeler `MetaService` (canonical + hreflang via `TranslationGroupId`)
- Fichiers i18n `front/public/assets/i18n/*.json` (clés titre/description par page, 8 langues)
- `front/src/index.html` (meta statiques à neutraliser)
- Backend (optionnel) : endpoint d'inventaire des slugs publiés par langue pour le sitemap

## Points d'attention

- **SSR obligatoire** : sans rendu serveur, les meta/JSON-LD ne sont pas vus par les crawlers.
- **hreflang réciproque** : chaque version doit pointer vers toutes les autres + elle-même.
- **Pas de contenu dupliqué** : canonical correct sur les variantes de langue/tri.
- **i18n** : les meta sont aussi des textes → clés (feature 10).
- **Validation** : tester avec les outils de rich results / un crawler avant prod.

## Critères d'acceptation

- **Les pages indexables sont rendues côté serveur** (contenu + meta visibles sans JS).
- **Titre + description traduits dans chaque langue** (vérifié sur `zh-Hans`/`ja`, pas de FR résiduel).
- **Le contenu réel** (modules, leçons, topics publiés) est indexable et présent dans le sitemap, par langue.
- Les pages traduites exposent des **`hreflang` réciproques + `x-default`** pointant les **vraies URLs** des versions (`TranslationGroupId`), avec canonical propre par langue.
- OG (`og:locale` + alternates, vraie `og:image`) et Twitter card valides ; JSON-LD avec `inLanguage` pour tutos et forum.
- `sitemap.xml` (statique **et** dynamique par langue) et `robots.txt` servis et valides.
- Test crawler/inspection d'URL concluant dans ≥ 3 langues dont une non-latine ; Lighthouse SEO ≥ 95 (feature 12).
