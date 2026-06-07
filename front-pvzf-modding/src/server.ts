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
  buildSitemapXml,
  buildWebManifest,
  getSitemapEntries,
} from './app/services/meta/sitemap.service';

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
 * Handle all other requests by rendering the Angular application.
 */
app.use((req, res, next) => {
  angularApp
    .handle(req)
    .then((response) =>
      response ? writeResponseToNodeResponse(response, res) : next(),
    )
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
