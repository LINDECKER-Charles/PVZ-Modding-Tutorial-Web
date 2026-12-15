import {
  AngularNodeAppEngine,
  createNodeRequestHandler,
  isMainModule,
  writeResponseToNodeResponse,
} from '@angular/ssr/node';
import compression from 'compression';
import express from 'express';
import { randomBytes } from 'node:crypto';
import { join } from 'node:path';
import { routes } from './app/app.routes';
import { buildSiteUrl, NOINDEX_ROBOTS, resolveSeoIndexable, siteConfig } from './app/site.config';
import {
  buildRobotsTxt,
  buildSitemapIndexXml,
  buildSitemapXml,
  buildWebManifest,
  getContentSitemapEntries,
  getSitemapEntries,
  hubLastModified,
  SitemapContentItem,
  SitemapFile,
  splitSitemaps,
} from './app/services/meta/sitemap.service';
import {
  canonicalLocalizedPath,
  robotsHeaderFor,
  stampHtmlRoot,
} from './app/services/meta/seo-http';
import { FONT_CORS_ORIGIN, isPublicFont } from './app/core/font-cors-policy';
import { HTML_CACHE_CONTROL, staticCacheControl } from './app/core/http-cache-policy';
import {
  canonicalLanguage,
  DEFAULT_LANGUAGE,
  matchNavigatorLanguage,
} from './app/models/i18n/i18n.model';
import { environment } from './environments/environment';

const browserDistFolder = join(import.meta.dirname, '../browser');

/**
 * Indexation par les moteurs : production uniquement (`PVZF_SEO_INDEXABLE=true`). Hors
 * production, chaque réponse porte `X-Robots-Tag: noindex`, robots.txt interdit tout
 * et chaque page rend `<meta name="robots" content="noindex">`.
 */
const siteIndexable = resolveSeoIndexable();

/**
 * CSP à nonce par requête : Angular (event replay / hydratation) injecte des scripts
 * inline au rendu SSR, incompatibles avec `script-src 'self'` seul. Le placeholder
 * `ngCspNonce` de index.html est substitué par un nonce aléatoire à chaque réponse
 * HTML, et la CSP est posée ici (Apache ne la pose qu'en fallback via setifempty).
 */
const CSP_NONCE_PLACEHOLDER = 'NG_CSP_NONCE';

/**
 * Origine de l'API à autoriser dans `connect-src`. En prod/test l'API est
 * same-origin (`apiUrl === siteUrl`) et retombe sur `'self'` ; en dev elle vit
 * sur un port distinct (`localhost:5050`) et doit être déclarée explicitement,
 * sinon les XHR cross-origin sont bloqués par la CSP.
 */
const apiOrigin = (() => {
  try {
    return new URL(environment.apiUrl).origin;
  } catch {
    return '';
  }
})();

/**
 * Origine WebSocket des hubs SignalR. En prod (HTTPS) c'est `wss://` déjà couvert
 * par le `wss:` global ; en dev l'API HTTP négocie un transport `ws://` non chiffré
 * qui doit être autorisé explicitement.
 */
const apiWsOrigin = apiOrigin.replace(/^http/, 'ws');

const connectSources = ["'self'", 'wss:', apiOrigin, apiWsOrigin].filter(Boolean).join(' ');

const buildContentSecurityPolicy = (nonce: string): string =>
  [
    "default-src 'self'",
    "base-uri 'self'",
    "object-src 'none'",
    `script-src 'self' 'nonce-${nonce}'`,
    "style-src 'self' 'unsafe-inline'",
    `img-src 'self' https: data: blob:${apiOrigin ? ` ${apiOrigin}` : ''}`,
    "font-src 'self'",
    `connect-src ${connectSources}`,
    'frame-src https://www.youtube-nocookie.com https://player.vimeo.com',
    "frame-ancestors 'none'",
    "form-action 'self'",
    'upgrade-insecure-requests',
  ].join('; ');

/**
 * Anti-SSRF d'Angular SSR 22 : toute requête dont `Host` / `X-Forwarded-Host` n'est pas
 * listé reçoit un 400. Source de vérité = `siteUrl` (figée au build, ou `PVZF_SITE_URL` au
 * démarrage pour l'image docker) ; le loopback couvre l'exécution locale et un proxy qui ne
 * préserve pas l'en-tête `Host`. Passer l'option désactive la lecture native de
 * `NG_ALLOWED_HOSTS` : on la fusionne ici pour garder l'ajout d'alias de domaine au runtime.
 */
const allowedHosts = [
  ...(environment.siteUrl ? [new URL(environment.siteUrl).hostname] : []),
  'localhost',
  '127.0.0.1',
  ...(process.env['NG_ALLOWED_HOSTS'] ?? '')
    .split(/[\s,]+/)
    .map((host) => host.trim())
    .filter(Boolean),
];

const app = express();
// Ne pas révéler la pile applicative (en-tête X-Powered-By: Express).
app.disable('x-powered-by');
const angularApp = new AngularNodeAppEngine({
  allowedHosts,
  // Depuis Angular 22, les en-têtes X-Forwarded-* sont ignorés par défaut. Le SSR tourne
  // derrière nginx et l'edge Caddy, qui les réécrivent : on ne fait confiance qu'à
  // host + proto, nécessaires pour reconstruire l'URL publique de la requête.
  trustProxyHeaders: ['x-forwarded-host', 'x-forwarded-proto'],
});

/**
 * Compression des réponses (HTML SSR, statiques, sitemap). Sans elle, un Node
 * exposé en direct (mesure Lighthouse locale, PM2 sans reverse proxy) sert tout
 * en identity. Le middleware enveloppe `res.write`/`res.end` : compatible avec
 * le streaming de `writeResponseToNodeResponse` comme avec `res.send`, et
 * orthogonal à la CSP (en-têtes inchangés).
 */
app.use(compression());

if (!siteIndexable) {
  app.use((_req, res, next) => {
    res.setHeader('X-Robots-Tag', NOINDEX_ROBOTS);
    next();
  });
}

/**
 * Sonde de vivacité (healthcheck conteneur). Déclarée avant la redirection de
 * langue, qui renverrait sinon un 302 vers `/{lang}/healthz`. Ne dépend d'aucun
 * service aval : une API indisponible ne doit pas faire redémarrer le SSR.
 */
app.get('/healthz', (_req, res) => {
  res.setHeader('Cache-Control', 'no-store');
  res.type('text/plain').send('ok');
});

/**
 * Example Express Rest API endpoints can be defined here.
 * Uncomment and define endpoints as necessary.
 *
 * Example:
 * ```ts
 * app.get('/api/{*splat}', (req, res) => {
 *   // Handle API request
 * });
 * ```
 */

// --- Sitemaps dynamiques : inventaire des contenus publiés (slugs par langue) ---

/**
 * Origine de l'API vue du serveur Node : l'API interne du stack en conteneur
 * (`PVZF_API_ORIGIN`), sinon l'origine figée au build (déploiements historiques).
 */
const serverApiOrigin = process.env['PVZF_API_ORIGIN'] || environment.apiUrl;

const SITEMAP_INVENTORY_URL = `${serverApiOrigin}/api/seo/sitemap-inventory`;
const SITEMAP_CACHE_TTL_MS = 60 * 60 * 1000;
const SITEMAP_CACHE_CONTROL = 'public, max-age=3600';

let sitemapCache: { files: SitemapFile[]; expiresAt: number } | null = null;

/**
 * Sitemaps du site (pages statiques indexables + contenu publié), répartis par langue
 * et découpés sous les limites du protocole. L'inventaire du back est mis en cache
 * 1 h ; s'il est indisponible, le dernier jeu connu est servi, et à défaut null (503 :
 * un sitemap amputé de tout le contenu ne doit pas passer pour l'état du site).
 */
const getSitemapFiles = async (): Promise<SitemapFile[] | null> => {
  if (sitemapCache && sitemapCache.expiresAt > Date.now()) {
    return sitemapCache.files;
  }

  try {
    const response = await fetch(SITEMAP_INVENTORY_URL, {
      headers: { Accept: 'application/json' },
      signal: AbortSignal.timeout(5000),
    });
    if (!response.ok) throw new Error(`Inventory HTTP ${response.status}`);

    const items = (await response.json()) as SitemapContentItem[];
    const files = splitSitemaps([
      ...getSitemapEntries(routes, hubLastModified(items)),
      ...getContentSitemapEntries(items),
    ]);
    sitemapCache = { files, expiresAt: Date.now() + SITEMAP_CACHE_TTL_MS };
    return files;
  } catch (error) {
    console.error('Sitemap inventory unavailable', error);
    return sitemapCache?.files ?? null;
  }
};

const sendSitemapUnavailable = (res: express.Response): void => {
  res.setHeader('Retry-After', '300');
  res.setHeader('Cache-Control', 'no-store');
  res.status(503).type('text/plain').send('Sitemap temporarily unavailable');
};

app.get('/sitemap.xml', async (_req, res) => {
  const files = await getSitemapFiles();
  if (!files) {
    sendSitemapUnavailable(res);
    return;
  }

  res.header('Content-Type', 'application/xml; charset=utf-8');
  res.header('Cache-Control', SITEMAP_CACHE_CONTROL);
  res.send(buildSitemapIndexXml(files));
});

app.get('/sitemaps/:file', async (req, res, next) => {
  const name = /^(.+)\.xml$/.exec(req.params.file)?.[1];
  if (!name) {
    next();
    return;
  }

  const files = await getSitemapFiles();
  if (!files) {
    sendSitemapUnavailable(res);
    return;
  }

  const file = files.find((f) => f.name === name);
  if (!file) {
    res.status(404).type('text/plain').send('Not Found');
    return;
  }

  res.header('Content-Type', 'application/xml; charset=utf-8');
  res.header('Cache-Control', SITEMAP_CACHE_CONTROL);
  res.send(buildSitemapXml(file.entries));
});

app.get('/robots.txt', (_req, res) => {
  const robotsTxt = buildRobotsTxt(buildSiteUrl('/sitemap.xml'), siteIndexable);

  res.header('Content-Type', 'text/plain; charset=utf-8');
  res.header('Cache-Control', 'public, max-age=3600');
  res.send(robotsTxt);
});

app.get('/site.webmanifest', (_req, res) => {
  res.header('Content-Type', 'application/manifest+json; charset=utf-8');
  res.header('Cache-Control', 'public, max-age=3600');
  res.send(buildWebManifest(siteConfig.name));
});

app.use(
  express.static(browserDistFolder, {
    index: false,
    redirect: false,
    // Politique par famille de fichiers (hachés, catalogues i18n, assets à nom stable) ;
    // polices en CORS ouvert pour les e-mails qui les chargent.
    setHeaders: (res, filePath) => {
      res.setHeader('Cache-Control', staticCacheControl(filePath));
      if (isPublicFont(filePath)) res.setHeader('Access-Control-Allow-Origin', FONT_CORS_ORIGIN);
    },
  }),
);

/** Langue canonique du 1er segment de chemin (repli : langue par défaut). */
const requestLanguage = (pathname: string): string =>
  canonicalLanguage(pathname.split('/').filter(Boolean)[0]) ?? DEFAULT_LANGUAGE;

/** Langue préférée déduite de l'en-tête Accept-Language (q-values respectées). */
const detectRequestLanguage = (acceptLanguage: string | undefined): string => {
  if (!acceptLanguage) return DEFAULT_LANGUAGE;

  const codes = acceptLanguage
    .split(',')
    .map((part) => {
      const [code, ...params] = part.trim().split(';');
      const qParam = params.find((p) => p.trim().startsWith('q='));
      const q = qParam ? Number.parseFloat(qParam.trim().slice(2)) : 1;
      return { code: code.trim(), q: Number.isNaN(q) ? 0 : q };
    })
    .filter((c) => c.code && c.code !== '*')
    .sort((a, b) => b.q - a.q)
    .map((c) => c.code);

  return matchNavigatorLanguage(codes);
};

/** Partie requête de l'URL d'origine (`?a=1`), conservée par les redirections. */
const querySuffix = (originalUrl: string): string =>
  originalUrl.includes('?') ? originalUrl.slice(originalUrl.indexOf('?')) : '';

/**
 * Redirections SEO, toujours en un seul saut :
 * - chemin localisé non canonique (`/EN/forum`, `/zh/forum`, `/fr/forum/`) => 301
 *   vers sa forme canonique ;
 * - fichier absent (extension, hors préfixe de langue) => 404 direct, sans rendu ;
 * - chemin sans langue (`/`, `/forum`...) => 302 vers la version localisée selon
 *   Accept-Language (dépend du visiteur, d'où 302 + Vary).
 */
app.use((req, res, next) => {
  const segments = req.path.split('/').filter(Boolean);
  const first = segments[0];

  if (first && canonicalLanguage(first)) {
    const canonical = canonicalLocalizedPath(req.path);
    if (canonical) {
      res.redirect(301, `${canonical}${querySuffix(req.originalUrl)}`);
      return;
    }
    next();
    return;
  }
  if (first && /\.[a-z0-9]+$/i.test(req.path)) {
    res.status(404).type('text/plain').send('Not Found');
    return;
  }

  const lang = detectRequestLanguage(req.headers['accept-language']);
  const rest = segments.length ? `/${segments.join('/')}` : '';

  res.setHeader('Vary', 'Accept-Language');
  res.redirect(302, `/${lang}${rest}${querySuffix(req.originalUrl)}`);
});

/**
 * Handle all other requests by rendering the Angular application.
 */
app.use((req, res, next) => {
  angularApp
    .handle(req)
    .then(async (response) => {
      if (!response) {
        next();
        return;
      }

      const contentType = response.headers.get('content-type') ?? '';
      if (!contentType.includes('text/html')) {
        await writeResponseToNodeResponse(response, res);
        return;
      }

      const nonce = randomBytes(16).toString('base64');
      const lang = requestLanguage(req.path);
      const rendered = await response.text();
      const html = stampHtmlRoot(rendered, lang, siteIndexable).replaceAll(CSP_NONCE_PLACEHOLDER, nonce);
      res.status(response.status);
      response.headers.forEach((value, key) => {
        if (key.toLowerCase() === 'content-length') return;
        res.setHeader(key, value);
      });
      // Miroir HTTP de la meta robots (pages privées, 404, hors production).
      const robots = robotsHeaderFor(rendered, siteIndexable);
      if (robots) {
        res.setHeader('X-Robots-Tag', robots);
      } else {
        res.removeHeader('X-Robots-Tag');
      }
      res.setHeader('Content-Type', 'text/html; charset=utf-8');
      res.setHeader('Content-Security-Policy', buildContentSecurityPolicy(nonce));
      if (!response.headers.has('cache-control')) {
        res.setHeader('Cache-Control', HTML_CACHE_CONTROL);
      }
      res.send(html);
    })
    .catch(next);
});

/**
 * Start the server if this module is the main entry point, or it is ran via PM2.
 * The server listens on the port defined by the `PORT` environment variable, or defaults to 4000.
 */
if (isMainModule(import.meta.url) || process.env['pm_id']) {
  // Build `docker` : origine publique non figée au build (cf. environment.docker.ts) ;
  // le serveur refuse de démarrer sans elle plutôt que de rendre des URLs relatives.
  if (!environment.siteUrl) {
    throw new Error('PVZF_SITE_URL manquant : origine publique du site (ex. https://modding.pvzf-almanac.com)');
  }

  const port = process.env['PORT'] || 4000;
  app.listen(port, (error) => {
    if (error) {
      throw error;
    }

    console.log(`Node Express server listening on http://localhost:${port}`);
  });
}

/**
 * Request handler used by the Angular CLI (for dev-server and during build) or Firebase Cloud Functions.
 */
export const reqHandler = createNodeRequestHandler(app);
