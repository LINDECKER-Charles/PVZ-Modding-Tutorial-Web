import { mergeApplicationConfig, ApplicationConfig, Provider } from '@angular/core';
import { HTTP_TRANSFER_CACHE_ORIGIN_MAP } from '@angular/common/http';
import { provideServerRendering, withRoutes } from '@angular/ssr';
import { TranslateLoader } from '@ngx-translate/core';
import { appConfig } from './app.config';
import { serverRoutes } from './app.routes.server';
import { TranslateServerLoader } from './core/i18n/translate-server.loader';
import { SSR_API_ORIGIN } from './core/interceptors/ssr-api-origin.interceptor';
import { environment } from '../environments/environment';

/**
 * Build `docker` : les appels API du rendu serveur partent vers l'API interne du stack
 * (`PVZF_API_ORIGIN`). Le cache de transfert indexe alors ces réponses sous l'origine
 * publique, celle que le navigateur interroge à l'hydratation : sans cette table, il
 * refait chaque appel et l'hôte interne fuit dans le HTML.
 */
const internalApiOrigin = process.env['PVZF_API_ORIGIN'] || null;

const internalApiProviders: Provider[] =
  internalApiOrigin && environment.apiUrl
    ? [
        { provide: SSR_API_ORIGIN, useValue: internalApiOrigin },
        {
          provide: HTTP_TRANSFER_CACHE_ORIGIN_MAP,
          useValue: { [new URL(internalApiOrigin).origin]: new URL(environment.apiUrl).origin },
        },
      ]
    : [];

const serverConfig: ApplicationConfig = {
  providers: [
    provideServerRendering(withRoutes(serverRoutes)),
    // Côté SSR, les catalogues i18n sont lus sur disque (le loader HTTP relatif du
    // navigateur est inopérant côté Node). Déclaré après appConfig => prioritaire.
    { provide: TranslateLoader, useClass: TranslateServerLoader },
    ...internalApiProviders,
  ]
};

export const config = mergeApplicationConfig(appConfig, serverConfig);
