# 09 · Mise en place du SEO

> Phase 2 — Pré-prod · Dépend de : [01](./01-upload-images-forum-tuto.md), [02](./02-sharp-formats-alternatifs-seo.md), [06](./06-tutoriels-multilingues.md), [07](./07-preprod-mentions-legales.md) · Débloque : [12 Lighthouse](./12-test-accessibilite-e2e-lighthouse.md)

## Objectif

Mettre en place le **SEO complet** : balises meta dynamiques, Open Graph/Twitter cards, `hreflang` multilingue, données structurées, sitemap et robots, rendu SSR exploité.

## État existant

- `front/src/app/services/meta/meta.service.ts` + `meta.service.spec.ts` : service de meta déjà amorcé.
- `front/src/app/services/meta/sitemap.service.ts` : service sitemap amorcé.
- SSR déjà intégré (commit i18n SSR) → crucial pour l'indexation.
- `alt`/`og:image` rendus possibles par les features 01/02.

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

## Fichiers impactés

- `front/src/app/services/meta/` (meta + sitemap)
- Composants de page (forum, tutorial, user, misc)
- Config SSR / serveur (route `sitemap.xml`, `robots.txt`)
- Backend si le sitemap est généré côté API (endpoints d'inventaire)

## Points d'attention

- **SSR obligatoire** : sans rendu serveur, les meta/JSON-LD ne sont pas vus par les crawlers.
- **hreflang réciproque** : chaque version doit pointer vers toutes les autres + elle-même.
- **Pas de contenu dupliqué** : canonical correct sur les variantes de langue/tri.
- **i18n** : les meta sont aussi des textes → clés (feature 10).
- **Validation** : tester avec les outils de rich results / un crawler avant prod.

## Critères d'acceptation

- Chaque page a un titre/description uniques et des balises OG/Twitter valides.
- Les pages multilingues exposent des `hreflang` réciproques + `x-default`.
- `sitemap.xml` et `robots.txt` sont servis et valides.
- JSON-LD présent et valide pour tutos et forum.
- Lighthouse SEO ≥ 95 (feature 12).
