import {
  AngularNodeAppEngine,
  createNodeRequestHandler,
  isMainModule,
  writeResponseToNodeResponse,
} from '@angular/ssr/node';
import express from 'express';
import { join } from 'node:path';
import { routes } from './app/app.routes';
import { buildSiteUrl, siteConfig } from './app/site.config';
import {
  buildRobotsTxt,
  buildSeoHead,
  buildSitemapXml,
  buildWebManifest,
  getSitemapEntries,
} from './app/services/meta/sitemap.service';
import { canonicalLanguage, DEFAULT_LANGUAGE } from './app/models/i18n/i18n.model';

const browserDistFolder = join(import.meta.dirname, '../browser');
const sitemapLastModified = new Date().toISOString().split('T')[0];

const app = express();
const angularApp = new AngularNodeAppEngine();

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

app.get('/sitemap.xml', (_req, res) => {
  const xml = buildSitemapXml(getSitemapEntries(routes, sitemapLastModified));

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
 * Réécrit le HTML rendu par Angular pour garantir un SEO correct dès le rendu SSR :
 * `<html lang>` aligné sur l'URL, canonical localisé et alternates hreflang (pages indexables).
 * Indispensable car la mise à jour côté composant (NavigationEnd) n'est pas reflétée
 * dans la réponse SSR initiale.
 */
const injectSeo = (html: string, pathname: string): string => {
  const { lang, neutralPath } = splitLangPath(pathname);

  // Normalise la balise <html> : retire tout attribut lang existant (le rendu SSR peut
  // en émettre plusieurs avec la langue par défaut) puis en réinjecte un seul, localisé.
  const out0 = html.replace(/<html\b[^>]*>/i, (tag) => {
    const cleaned = tag.replace(/\s+lang="[^"]*"/gi, '');
    return cleaned.replace(/^<html\b/i, `<html lang="${lang}"`);
  });
  let out = out0;

  // Retire le canonical statique de index.html (remplacé par la version localisée).
  out = out.replace(/\s*<link rel="canonical"[^>]*>/i, '');

  const seoHead = buildSeoHead(routes, lang, neutralPath);
  if (seoHead) {
    out = out.replace(/<\/head>/i, `${seoHead}\n  </head>`);
  }

  return out;
};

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

      const html = injectSeo(await response.text(), req.path);
      res.status(response.status);
      response.headers.forEach((value, key) => {
        if (key.toLowerCase() === 'content-length') return;
        res.setHeader(key, value);
      });
      res.setHeader('Content-Type', 'text/html; charset=utf-8');
      res.send(html);
    })
    .catch(next);
});

/**
 * Start the server if this module is the main entry point, or it is ran via PM2.
 * The server listens on the port defined by the `PORT` environment variable, or defaults to 4000.
 */
if (isMainModule(import.meta.url) || process.env['pm_id']) {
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
