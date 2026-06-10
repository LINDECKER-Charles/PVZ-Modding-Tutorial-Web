import { Route, Routes } from '@angular/router';

import { DEFAULT_LANGUAGE, SUPPORTED_LANGUAGES } from '../../models/i18n/i18n.model';
import { buildSiteUrl } from '../../site.config';
import { contentAlternates, ContentVariant } from './content-seo.service';

type RouteData = {
  canonical?: string;
  sitemap?: {
    changeFrequency?: 'daily' | 'weekly' | 'monthly' | 'yearly';
    indexable?: boolean;
    priority?: number;
  };
};

/** Une route indexable « neutre » (sans préfixe de langue), multipliée ensuite par langue. */
type IndexableRoute = {
  changeFrequency: 'daily' | 'weekly' | 'monthly' | 'yearly';
  /** Chemin applicatif sans langue : '' pour la racine, 'forum', 'tutorial/blocks'... */
  path: string;
  priority: number;
};

/** Entrée finale du sitemap : une URL localisée + ses alternates hreflang. */
export type SitemapEntry = {
  alternates: { hreflang: string; href: string }[];
  changeFrequency: 'daily' | 'weekly' | 'monthly' | 'yearly';
  lastModified: string;
  priority: number;
  url: string;
};

const DEFAULT_PRIORITY = 0.5;
const DEFAULT_FREQUENCY = 'monthly';

const normalizeSegment = (segment?: string): string => {
  if (!segment || segment === '/') return '';
  return segment.replace(/^\/+|\/+$/g, '');
};

const buildPath = (parentPath: string, routePath?: string): string => {
  const parent = normalizeSegment(parentPath);
  const child = normalizeSegment(routePath);
  if (!child) return parent;
  if (!parent) return child;
  return `${parent}/${child}`;
};

const isSitemapEligible = (route: Route, data: RouteData): boolean => {
  if (route.path === undefined || route.path === '**') return false;
  if (route.redirectTo || route.path.includes(':') || route.path.includes('*')) return false;
  if (data.sitemap?.indexable === false) return false;
  return true;
};

/**
 * Parcourt l'arbre applicatif (enfants du segment `:lang`) et collecte les chemins
 * indexables, sans préfixe de langue. Le segment `:lang` lui-même est ignoré : ses
 * enfants sont remontés à la racine neutre.
 */
const collectIndexableRoutes = (routes: Routes, parentPath = ''): IndexableRoute[] => {
  return routes.flatMap((route) => {
    // Le parent `:lang` n'est pas une page : on descend directement dans ses enfants.
    if (route.path === ':lang') {
      return collectIndexableRoutes(route.children ?? [], parentPath);
    }

    const data = (route.data ?? {}) as RouteData;
    const path = buildPath(parentPath, route.path);
    const entries: IndexableRoute[] = [];

    if (isSitemapEligible(route, data)) {
      entries.push({
        changeFrequency: data.sitemap?.changeFrequency ?? DEFAULT_FREQUENCY,
        path,
        priority: data.sitemap?.priority ?? (route.path === '' && !parentPath ? 1 : DEFAULT_PRIORITY),
      });
    }

    if (route.children?.length) {
      entries.push(...collectIndexableRoutes(route.children, path));
    }

    return entries;
  });
};

/** URL absolue localisée : `<origin>/<lang>` ou `<origin>/<lang>/<path>`. */
export const localizedUrl = (lang: string, path: string): string =>
  buildSiteUrl(path ? `/${lang}/${path}` : `/${lang}`);

/**
 * Liste des chemins neutres indexables (sans langue), pour la résolution SEO
 * côté serveur (canonical + hreflang du rendu SSR initial).
 */
export const getIndexablePaths = (routes: Routes): string[] =>
  collectIndexableRoutes(routes).map((r) => r.path);

/**
 * Construit le bloc `<link>` SEO (canonical + hreflang) pour un chemin neutre donné,
 * si et seulement si ce chemin est indexable. Sinon renvoie une chaîne vide.
 */
export const buildSeoHead = (routes: Routes, lang: string, neutralPath: string): string => {
  const indexable = getIndexablePaths(routes).includes(neutralPath);
  if (!indexable) return '';

  const canonical = localizedUrl(lang, neutralPath);
  const alternates = [
    ...SUPPORTED_LANGUAGES.map((code) => `    <link rel="alternate" hreflang="${code}" href="${localizedUrl(code, neutralPath)}" />`),
    `    <link rel="alternate" hreflang="x-default" href="${localizedUrl(DEFAULT_LANGUAGE, neutralPath)}" />`,
  ].join('\n');

  return `    <link rel="canonical" href="${canonical}" />\n${alternates}`;
};

/**
 * Génère une entrée de sitemap par couple (route indexable × langue), chacune
 * portant l'ensemble des alternates hreflang (toutes langues + x-default).
 */
export const getSitemapEntries = (routes: Routes, lastModified: string): SitemapEntry[] => {
  const indexable = collectIndexableRoutes(routes);
  const seen = new Set<string>();

  return indexable.flatMap((route) => {
    const alternates = [
      ...SUPPORTED_LANGUAGES.map((lang) => ({
        hreflang: lang,
        href: localizedUrl(lang, route.path),
      })),
      { hreflang: 'x-default', href: localizedUrl(DEFAULT_LANGUAGE, route.path) },
    ];

    return SUPPORTED_LANGUAGES.map((lang) => {
      const url = localizedUrl(lang, route.path);
      if (seen.has(url)) return null;
      seen.add(url);
      return {
        alternates,
        changeFrequency: route.changeFrequency,
        lastModified,
        priority: route.priority,
        url,
      } satisfies SitemapEntry;
    }).filter((e): e is SitemapEntry => e !== null);
  });
};

// --- Contenu dynamique (modules / mini-cours / topics publiés, par langue) ---

export type SitemapContentType = 'module' | 'lesson' | 'topic';

/** Item d'inventaire renvoyé par le back (`GET /api/seo/sitemap-inventory`). */
export interface SitemapContentItem {
  type: SitemapContentType;
  slug: string;
  language: string;
  /** Groupe de traductions partagé entre variantes (null = contenu non traduit). */
  translationGroupId?: string | null;
  updatedAt?: string | null;
}

/** Chemin applicatif neutre de chaque type de contenu. */
export const CONTENT_BASE_PATHS: Readonly<Record<SitemapContentType, string>> = {
  module: 'tutorial/module',
  lesson: 'tutorial/lecon',
  topic: 'forum',
};

const CONTENT_PRIORITIES: Readonly<Record<SitemapContentType, number>> = {
  module: 0.7,
  lesson: 0.7,
  topic: 0.6,
};

const CONTENT_FREQUENCIES: Readonly<Record<SitemapContentType, SitemapEntry['changeFrequency']>> = {
  module: 'weekly',
  lesson: 'weekly',
  topic: 'weekly',
};

/**
 * Entrées de sitemap du contenu publié : une URL par contenu, dans SA langue
 * (slug réel), avec les alternates hreflang réciproques du groupe de traductions
 * (jamais de substitution naïve du préfixe de langue). `x-default` = version en
 * langue par défaut si elle existe.
 */
export const getContentSitemapEntries = (
  items: readonly SitemapContentItem[],
  fallbackLastModified: string,
): SitemapEntry[] => {
  // Regroupe les variantes traduites (même type + même groupe).
  const groups = new Map<string, SitemapContentItem[]>();
  for (const item of items) {
    const key = item.translationGroupId
      ? `${item.type}:${item.translationGroupId}`
      : `${item.type}:solo:${item.slug}`;
    const group = groups.get(key);
    if (group) {
      group.push(item);
    } else {
      groups.set(key, [item]);
    }
  }

  const entries: SitemapEntry[] = [];
  const seen = new Set<string>();

  for (const group of groups.values()) {
    for (const item of group) {
      const basePath = CONTENT_BASE_PATHS[item.type];
      const url = localizedUrl(item.language, `${basePath}/${item.slug}`);
      if (seen.has(url)) continue;
      seen.add(url);

      const self: ContentVariant = { language: item.language, slug: item.slug };
      const others: ContentVariant[] = group
        .filter((g) => g !== item)
        .map((g) => ({ language: g.language, slug: g.slug }));

      entries.push({
        alternates: contentAlternates(basePath, self, others),
        changeFrequency: CONTENT_FREQUENCIES[item.type],
        lastModified: item.updatedAt?.split('T')[0] ?? fallbackLastModified,
        priority: CONTENT_PRIORITIES[item.type],
        url,
      });
    }
  }

  return entries;
};

const escapeXml = (value: string): string =>
  value
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&apos;');

export const buildSitemapXml = (entries: SitemapEntry[]): string => {
  const urls = entries
    .map((entry) => {
      const links = entry.alternates
        .map(
          (alt) =>
            `    <xhtml:link rel="alternate" hreflang="${alt.hreflang}" href="${escapeXml(alt.href)}" />`,
        )
        .join('\n');
      return `  <url>
    <loc>${escapeXml(entry.url)}</loc>
${links ? `${links}\n` : ''}    <lastmod>${entry.lastModified}</lastmod>
    <changefreq>${entry.changeFrequency}</changefreq>
    <priority>${entry.priority.toFixed(1)}</priority>
  </url>`;
    })
    .join('\n');

  // Chrome 145+ n'embarque plus de visualiseur XML (retrait XSLT) : sans feuille de
  // style, la sitemap s'affiche en texte plat. XML + CSS reste la voie supportée
  // (compatible CSP `style-src 'self'`) ; sans effet sur les crawlers.
  return `<?xml version="1.0" encoding="UTF-8"?>
<?xml-stylesheet type="text/css" href="/sitemap.css"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">
${urls}
</urlset>`;
};

export const buildRobotsTxt = (sitemapUrl: string): string => `User-agent: *
Allow: /
Disallow: /*/admin
Disallow: /*/messages
Disallow: /*/profil
Disallow: /*/friend
Disallow: /*/notifications
Disallow: /*/check-email
Disallow: /*/verify
Disallow: /*/reset
Disallow: /*/send-reset-password
Disallow: /*/forum/new
Disallow: /*/tutorial/import
Disallow: /*/donation/success
Disallow: /*/donation/cancel
Disallow: /*/donation/history
Disallow: /*/*/edit$
Disallow: /*/*/new$

Sitemap: ${sitemapUrl}
`;

export const buildWebManifest = (appName: string): string =>
  JSON.stringify(
    {
      name: appName,
      short_name: appName,
      icons: [
        {
          src: '/web-app-manifest-192x192.png',
          sizes: '192x192',
          type: 'image/png',
          purpose: 'maskable',
        },
        {
          src: '/web-app-manifest-512x512.png',
          sizes: '512x512',
          type: 'image/png',
          purpose: 'maskable',
        },
      ],
      theme_color: '#000000',
      background_color: '#000000',
      display: 'standalone',
    },
    null,
    2,
  );
