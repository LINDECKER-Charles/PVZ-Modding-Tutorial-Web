import { Route, Routes } from '@angular/router';

type RouteData = {
  canonical?: string;
  sitemap?: {
    changeFrequency?: 'daily' | 'weekly' | 'monthly' | 'yearly';
    indexable?: boolean;
    priority?: number;
  };
};

export type SitemapEntry = {
  changeFrequency: 'daily' | 'weekly' | 'monthly' | 'yearly';
  lastModified: string;
  priority: number;
  url: string;
};

const DEFAULT_PRIORITY = 0.5;
const DEFAULT_FREQUENCY = 'monthly';

const normalizeSegment = (segment?: string): string => {
  if (!segment || segment === '/') {
    return '';
  }

  return segment.replace(/^\/+|\/+$/g, '');
};

const buildPath = (parentPath: string, routePath?: string): string => {
  const normalizedParent = normalizeSegment(parentPath);
  const normalizedChild = normalizeSegment(routePath);

  if (!normalizedChild) {
    return normalizedParent;
  }

  if (!normalizedParent) {
    return normalizedChild;
  }

  return `${normalizedParent}/${normalizedChild}`;
};

const isSitemapEligible = (route: Route, data: RouteData): boolean => {
  if (!route.path || route.path === '**') {
    return false;
  }

  if (route.redirectTo || route.path.includes(':') || route.path.includes('*')) {
    return false;
  }

  if (data.sitemap?.indexable === false) {
    return false;
  }

  return true;
};

const collectRoutes = (
  routes: Routes,
  lastModified: string,
  parentPath = '',
): SitemapEntry[] => {
  return routes.flatMap((route) => {
    const routeData = (route.data ?? {}) as RouteData;
    const routePath = buildPath(parentPath, route.path);
    const entries: SitemapEntry[] = [];

    if (route.path === '' && parentPath === '' && routeData.sitemap?.indexable !== false) {
      entries.push({
        changeFrequency: routeData.sitemap?.changeFrequency ?? DEFAULT_FREQUENCY,
        lastModified,
        priority: routeData.sitemap?.priority ?? 1,
        url: routeData.canonical ?? '/',
      });
    } else if (isSitemapEligible(route, routeData)) {
      entries.push({
        changeFrequency: routeData.sitemap?.changeFrequency ?? DEFAULT_FREQUENCY,
        lastModified,
        priority: routeData.sitemap?.priority ?? DEFAULT_PRIORITY,
        url: routeData.canonical ?? `/${routePath}`,
      });
    }

    if (route.children?.length) {
      entries.push(...collectRoutes(route.children, lastModified, routePath));
    }

    return entries;
  });
};

const escapeXml = (value: string): string =>
  value
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&apos;');

export const getSitemapEntries = (routes: Routes, lastModified: string): SitemapEntry[] => {
  const seenUrls = new Set<string>();

  return collectRoutes(routes, lastModified).filter((entry) => {
    if (seenUrls.has(entry.url)) {
      return false;
    }

    seenUrls.add(entry.url);
    return true;
  });
};

export const buildSitemapXml = (entries: SitemapEntry[]): string => {
  const urls = entries
    .map(
      (entry) => `  <url>
    <loc>${escapeXml(entry.url)}</loc>
    <lastmod>${entry.lastModified}</lastmod>
    <changefreq>${entry.changeFrequency}</changefreq>
    <priority>${entry.priority.toFixed(1)}</priority>
  </url>`,
    )
    .join('\n');

  return `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${urls}
</urlset>`;
};

export const buildRobotsTxt = (sitemapUrl: string): string => `User-agent: *
Allow: /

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
