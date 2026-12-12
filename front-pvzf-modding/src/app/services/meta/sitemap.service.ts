import { Route, Routes } from '@angular/router';

import { canonicalLanguage, DEFAULT_LANGUAGE, SUPPORTED_LANGUAGES } from '../../models/i18n/i18n.model';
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
  /** Langue de l'URL : clé de répartition entre sitemaps. */
  language: string;
  /** Date réelle de dernière modification (W3C) ; absente si inconnue (jamais inventée). */
  lastModified?: string;
  priority: number;
  url: string;
};

/** Résolution de `lastmod` d'une page statique, par langue et chemin neutre. */
export type StaticLastModified = (language: string, path: string) => string | undefined;

/** Plafond d'URLs par sitemap : 50 000 autorisées, marge pour rester loin des 50 Mo
 *  (chaque URL porte jusqu'à 9 alternates hreflang). */
export const SITEMAP_MAX_URLS = 10_000;

/** Chemin public d'un sitemap enfant (`/sitemaps/<langue>-<n>.xml`). */
export const sitemapPath = (name: string): string => `/sitemaps/${name}.xml`;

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
 * Date W3C normalisée (UTC, à la seconde) d'une date ISO du back ; undefined si
 * absente ou invalide.
 */
export const toSitemapDate = (value: string | null | undefined): string | undefined => {
  if (!value) return undefined;
  const time = Date.parse(value);
  if (Number.isNaN(time)) return undefined;
  return new Date(time).toISOString().replace(/\.\d{3}Z$/, 'Z');
};

const latest = (dates: readonly (string | undefined)[]): string | undefined =>
  dates.filter((d): d is string => !!d).sort().at(-1);

/**
 * Génère une entrée de sitemap par couple (route indexable × langue), chacune
 * portant l'ensemble des alternates hreflang (toutes langues + x-default).
 * `lastmod` n'est émis que s'il est connu (cf. `hubLastModified`).
 */
export const getSitemapEntries = (
  routes: Routes,
  lastModified: StaticLastModified = () => undefined,
): SitemapEntry[] => {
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
      const modified = lastModified(lang, route.path);
      return {
        alternates,
        changeFrequency: route.changeFrequency,
        language: lang,
        ...(modified ? { lastModified: modified } : {}),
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
  /** Dernière modification visible de la page (contenu, activité, mini-cours...). */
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
 * Pages « hub » listant du contenu dans leur langue (le filtre de contenu suit la
 * langue de l'URL au rendu serveur) : leur `lastmod` est celui du contenu listé le
 * plus récent. Les autres pages statiques n'ont pas de date réelle connue.
 */
const HUB_CONTENT: Readonly<Record<string, readonly SitemapContentType[]>> = {
  forum: ['topic'],
  tutorial: ['module', 'lesson'],
};

export const hubLastModified =
  (items: readonly SitemapContentItem[]): StaticLastModified =>
  (language, path) => {
    const types = HUB_CONTENT[path];
    if (!types) return undefined;
    return latest(
      items
        .filter((item) => item.language === language && types.includes(item.type))
        .map((item) => toSitemapDate(item.updatedAt)),
    );
  };

/**
 * Entrées de sitemap du contenu publié : une URL par contenu, dans SA langue
 * (slug réel), avec les alternates hreflang réciproques du groupe de traductions
 * (jamais de substitution naïve du préfixe de langue). `x-default` = version en
 * langue par défaut si elle existe. Langue inconnue du registre => ignoré.
 */
export const getContentSitemapEntries = (items: readonly SitemapContentItem[]): SitemapEntry[] => {
  // Regroupe les variantes traduites (même type + même groupe).
  const groups = new Map<string, SitemapContentItem[]>();
  for (const item of items) {
    const language = canonicalLanguage(item.language);
    if (!language || !CONTENT_BASE_PATHS[item.type]) continue;
    const normalized = { ...item, language };
    const key = item.translationGroupId
      ? `${item.type}:${item.translationGroupId}`
      : `${item.type}:solo:${item.slug}`;
    const group = groups.get(key);
    if (group) {
      group.push(normalized);
    } else {
      groups.set(key, [normalized]);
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
      const modified = toSitemapDate(item.updatedAt);

      entries.push({
        alternates: contentAlternates(basePath, self, others),
        changeFrequency: CONTENT_FREQUENCIES[item.type],
        language: item.language,
        ...(modified ? { lastModified: modified } : {}),
        priority: CONTENT_PRIORITIES[item.type],
        url,
      });
    }
  }

  return entries;
};

/** Un sitemap enfant de l'index : `<langue>-<n>` et ses entrées (≤ `maxUrls`). */
export interface SitemapFile {
  name: string;
  entries: SitemapEntry[];
  lastModified?: string;
}

/**
 * Répartit les entrées en sitemaps par langue (ordre du registre), découpés en
 * tranches de `maxUrls` : `en-1`, `en-2`... Une langue sans URL n'a pas de sitemap.
 */
export const splitSitemaps = (
  entries: readonly SitemapEntry[],
  maxUrls = SITEMAP_MAX_URLS,
): SitemapFile[] =>
  SUPPORTED_LANGUAGES.flatMap((language) => {
    const own = entries.filter((entry) => entry.language === language);
    const files: SitemapFile[] = [];
    for (let start = 0; start < own.length; start += maxUrls) {
      const chunk = own.slice(start, start + maxUrls);
      const modified = latest(chunk.map((entry) => entry.lastModified));
      files.push({
        name: `${language}-${files.length + 1}`,
        entries: chunk,
        ...(modified ? { lastModified: modified } : {}),
      });
    }
    return files;
  });

const escapeXml = (value: string): string =>
  value
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&apos;');

// Chrome 145+ n'embarque plus de visualiseur XML (retrait XSLT) : sans feuille de
// style, la sitemap s'affiche en texte plat. XML + CSS reste la voie supportée
// (compatible CSP `style-src 'self'`) ; sans effet sur les crawlers.
const XML_PROLOG = `<?xml version="1.0" encoding="UTF-8"?>
<?xml-stylesheet type="text/css" href="/sitemap.css"?>`;

export const buildSitemapXml = (entries: readonly SitemapEntry[]): string => {
  const urls = entries
    .map((entry) => {
      const links = entry.alternates
        .map(
          (alt) =>
            `    <xhtml:link rel="alternate" hreflang="${alt.hreflang}" href="${escapeXml(alt.href)}" />`,
        )
        .join('\n');
      const lastmod = entry.lastModified ? `    <lastmod>${entry.lastModified}</lastmod>\n` : '';
      return `  <url>
    <loc>${escapeXml(entry.url)}</loc>
${links ? `${links}\n` : ''}${lastmod}    <changefreq>${entry.changeFrequency}</changefreq>
    <priority>${entry.priority.toFixed(1)}</priority>
  </url>`;
    })
    .join('\n');

  return `${XML_PROLOG}
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">
${urls}
</urlset>`;
};

/** Index des sitemaps (`/sitemap.xml`) : un `<sitemap>` par fichier enfant. */
export const buildSitemapIndexXml = (files: readonly SitemapFile[]): string => {
  const sitemaps = files
    .map((file) => {
      const lastmod = file.lastModified ? `\n    <lastmod>${file.lastModified}</lastmod>` : '';
      return `  <sitemap>
    <loc>${escapeXml(buildSiteUrl(sitemapPath(file.name)))}</loc>${lastmod}
  </sitemap>`;
    })
    .join('\n');

  return `${XML_PROLOG}
<sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${sitemaps}
</sitemapindex>`;
};

/**
 * Sections interdites d'exploration : espaces authentifiés et flux à jeton, sans
 * contenu public. Les pages publiques non indexables (connexion, inscription,
 * recherche, dons, 404) restent explorables : leur `noindex` doit pouvoir être lu,
 * un `Disallow` le masquerait (URL indexable sans contenu si elle est liée).
 */
const ROBOTS_DISALLOWED = [
  '/*/admin',
  '/*/messages',
  '/*/profil',
  '/*/friend',
  '/*/notifications',
  '/*/check-email',
  '/*/verify',
  '/*/reset',
  '/*/send-reset-password',
  '/*/forum/new',
  '/*/tutorial/import',
  '/*/donation/success',
  '/*/donation/cancel',
  '/*/donation/history',
  '/*/*/edit$',
  '/*/*/new$',
];

/**
 * robots.txt : production => exploration ouverte hors sections privées + Sitemap ;
 * tout autre environnement => exploration interdite, sans sitemap annoncé.
 */
export const buildRobotsTxt = (sitemapUrl: string, indexable: boolean): string =>
  indexable
    ? `User-agent: *
Allow: /
${ROBOTS_DISALLOWED.map((path) => `Disallow: ${path}`).join('\n')}

Sitemap: ${sitemapUrl}
`
    : `User-agent: *
Disallow: /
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
