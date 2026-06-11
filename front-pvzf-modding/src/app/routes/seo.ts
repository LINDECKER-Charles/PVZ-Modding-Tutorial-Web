import { buildSiteUrl, siteConfig } from '../site.config';

export type SitemapFrequency = 'daily' | 'weekly' | 'monthly' | 'yearly';

export type SitemapConfig = {
  changeFrequency?: SitemapFrequency;
  indexable?: boolean;
  priority?: number;
};

/**
 * Données SEO d'une route : clés i18n (résolues dans la langue de l'URL par `App`,
 * côté serveur comme côté client) au lieu de chaînes figées.
 * `descriptionKey` null => description générique du site (`seo.default.description`).
 * `contentSeo` true => page de contenu : canonical/hreflang/OG/JSON-LD posés par le
 * composant détail via `ContentSeoService` (slugs réels par langue), pas par `App`.
 *
 * IMPORTANT (sitemap) : `server.ts` construit sitemap.xml en parcourant STATIQUEMENT
 * l'arbre `routes` (les enfants chargés via `loadChildren` sont invisibles). Les
 * données des chemins indexables doivent donc rester portées par les routes
 * déclarées dans `app.routes.ts` (wrappers lazy inclus) ; grâce à
 * `paramsInheritanceStrategy: 'always'` (cf. app.config.ts), l'enfant `path: ''`
 * d'un wrapper hérite de ces données à l'exécution.
 */
export const seo = (
  titleKey: string,
  descriptionKey: string | null,
  path: string,
  sitemap: SitemapConfig = {},
  contentSeo = false,
) => ({
  data: {
    canonical: buildSiteUrl(path),
    contentSeo,
    descriptionKey: descriptionKey ?? 'seo.default.description',
    ogImage: buildSiteUrl(siteConfig.defaultOgImagePath),
    ogType: 'website',
    robots: sitemap.indexable === false ? 'noindex, nofollow' : 'index, follow',
    sitemap: {
      changeFrequency: sitemap.changeFrequency ?? 'monthly',
      indexable: sitemap.indexable ?? true,
      priority: sitemap.priority ?? 0.5,
    },
    titleKey,
  },
});
