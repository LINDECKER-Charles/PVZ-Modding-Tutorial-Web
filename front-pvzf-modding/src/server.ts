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
import { buildSiteUrl, siteConfig } from './app/site.config';
import {
  buildRobotsTxt,
  buildSitemapXml,
  buildWebManifest,
  getContentSitemapEntries,
  getSitemapEntries,
  SitemapContentItem,
  SitemapEntry,
} from './app/services/meta/sitemap.service';
import {
  canonicalLanguage,
  DEFAULT_LANGUAGE,
  matchNavigatorLanguage,
} from './app/models/i18n/i18n.model';
import { environment } from './environments/environment';

const browserDistFolder = join(import.meta.dirname, '../browser');
const sitemapLastModified = new Date().toISOString().split('T')[0];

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

// --- Sitemap dynamique : inventaire des contenus publiés (slugs par langue) ---

/**
 * Origine de l'API vue du serveur Node : l'API interne du stack en conteneur
 * (`PVZF_API_ORIGIN`), sinon l'origine figée au build (déploiements historiques).
 */
const serverApiOrigin = process.env['PVZF_API_ORIGIN'] || environment.apiUrl;

const SITEMAP_INVENTORY_URL = `${serverApiOrigin}/api/seo/sitemap-inventory`;
const SITEMAP_CACHE_TTL_MS = 60 * 60 * 1000;

let contentEntriesCache: { entries: SitemapEntry[]; expiresAt: number } | null = null;

/**
 * Entrées de sitemap du contenu publié (modules / mini-cours / topics, par langue),
 * alimentées par l'endpoint d'inventaire backend et mises en cache 1 h.
 * Back indisponible => sitemap statique seul (dégradation propre, pas de 500).
 */
const getCachedContentEntries = async (): Promise<SitemapEntry[]> => {
  if (contentEntriesCache && contentEntriesCache.expiresAt > Date.now()) {
    return contentEntriesCache.entries;
  }

  try {
    const response = await fetch(SITEMAP_INVENTORY_URL, {
      headers: { Accept: 'application/json' },
      signal: AbortSignal.timeout(5000),
    });
    if (!response.ok) throw new Error(`Inventory HTTP ${response.status}`);

    const items = (await response.json()) as SitemapContentItem[];
    const entries = getContentSitemapEntries(items, sitemapLastModified);
    contentEntriesCache = { entries, expiresAt: Date.now() + SITEMAP_CACHE_TTL_MS };
    return entries;
  } catch (error) {
    console.error('Sitemap inventory unavailable, serving static entries only', error);
    return contentEntriesCache?.entries ?? [];
  }
};

app.get('/sitemap.xml', async (_req, res) => {
  const contentEntries = await getCachedContentEntries();
  const xml = buildSitemapXml([...getSitemapEntries(routes, sitemapLastModified), ...contentEntries]);

  res.header('Content-Type', 'application/xml; charset=utf-8');
  res.header('Cache-Control', 'public, max-age=3600');
  res.send(xml);
});

app.get('/robots.txt', (_req, res) => {
  const robotsTxt = buildRobotsTxt(buildSiteUrl('/sitemap.xml'));

  res.header('Content-Type', 'text/plain; charset=utf-8');
  res.header('Cache-Control', 'public, max-age=3600');
  res.send(robotsTxt);
});

app.get('/site.webmanifest', (_req, res) => {
  res.header('Content-Type', 'application/manifest+json; charset=utf-8');
  res.header('Cache-Control', 'public, max-age=3600');
  res.send(buildWebManifest(siteConfig.name));
});

/**
 * Serve static files from /browser
 */
app.use(
  express.static(browserDistFolder, {
    maxAge: '1y',
    index: false,
    redirect: false,
  }),
);

/**
 * Découpe le chemin d'une requête `/:lang/<reste>` en langue canonique + chemin neutre.
 */
const splitLangPath = (pathname: string): { lang: string; neutralPath: string } => {
  const segments = pathname.split('/').filter(Boolean);
  const lang = canonicalLanguage(segments[0]) ?? DEFAULT_LANGUAGE;
  const neutralPath = canonicalLanguage(segments[0]) ? segments.slice(1).join('/') : segments.join('/');
  return { lang, neutralPath };
};

/**
 * Normalise `<html lang>` sur la langue de l'URL. Filet de sécurité : le rendu SSR
 * (LanguageService.alignToUrl) la pose déjà, mais les routes en RenderMode.Client
 * (admin, messagerie...) servent la coquille avec le lang statique de index.html.
 * Depuis la feature 09, canonical/hreflang/meta sont rendus PAR l'app côté serveur
 * (plus d'injection post-rendu, qui dupliquerait les balises).
 */
const injectSeo = (html: string, pathname: string): string => {
  const { lang } = splitLangPath(pathname);

  return html.replace(/<html\b[^>]*>/i, (tag) => {
    const cleaned = tag.replace(/\s+lang="[^"]*"/gi, '');
    return cleaned.replace(/^<html\b/i, `<html lang="${lang}"`);
  });
};

/** Sections privées : interdites d'indexation au niveau HTTP (X-Robots-Tag). */
const PRIVATE_PATH_RE =
  /^(admin|messages|friend|notifications|profil|check-email|verify|reset|send-reset-password|forum\/new|tutorial\/import|donation\/(success|cancel|history))(\/|$)|(\/(edit|new)$)/;

const isPrivatePath = (neutralPath: string): boolean => PRIVATE_PATH_RE.test(neutralPath);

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

/**
 * Redirection SEO/UX des URLs sans préfixe de langue (`/` et `/forum`...) vers la
 * version localisée selon Accept-Language. 302 (dépend de la langue) + Vary.
 * Les fichiers (extension) passent au middleware suivant.
 */
app.use((req, res, next) => {
  const segments = req.path.split('/').filter(Boolean);
  const first = segments[0];

  if (first && canonicalLanguage(first)) {
    next();
    return;
  }
  if (first && /\.[a-z0-9]+$/i.test(req.path)) {
    next();
    return;
  }

  const lang = detectRequestLanguage(req.headers['accept-language']);
  const rest = segments.length ? `/${segments.join('/')}` : '';
  const query = req.originalUrl.includes('?') ? req.originalUrl.slice(req.originalUrl.indexOf('?')) : '';

  res.setHeader('Vary', 'Accept-Language');
  res.redirect(302, `/${lang}${rest}${query}`);
});

/**
 * Handle all other requests by rendering the Angular application.
 */
app.use((req, res, next) => {
  const { neutralPath } = splitLangPath(req.path);
  if (isPrivatePath(neutralPath)) {
    res.setHeader('X-Robots-Tag', 'noindex, nofollow');
  }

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
      const html = injectSeo(await response.text(), req.path).replaceAll(CSP_NONCE_PLACEHOLDER, nonce);
      res.status(response.status);
      response.headers.forEach((value, key) => {
        if (key.toLowerCase() === 'content-length') return;
        res.setHeader(key, value);
      });
      res.setHeader('Content-Type', 'text/html; charset=utf-8');
      res.setHeader('Content-Security-Policy', buildContentSecurityPolicy(nonce));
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
