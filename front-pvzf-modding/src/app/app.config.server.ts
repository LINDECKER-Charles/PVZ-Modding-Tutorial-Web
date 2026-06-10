import { mergeApplicationConfig, ApplicationConfig } from '@angular/core';
import { provideServerRendering, withRoutes } from '@angular/ssr';
import { TranslateLoader } from '@ngx-translate/core';
import { appConfig } from './app.config';
import { serverRoutes } from './app.routes.server';
import { TranslateServerLoader } from './core/i18n/translate-server.loader';

const serverConfig: ApplicationConfig = {
  providers: [
    provideServerRendering(withRoutes(serverRoutes)),
    // Côté SSR, les catalogues i18n sont lus sur disque (le loader HTTP relatif du
    // navigateur est inopérant côté Node). Déclaré après appConfig => prioritaire.
    { provide: TranslateLoader, useClass: TranslateServerLoader },
  ]
};

export const config = mergeApplicationConfig(appConfig, serverConfig);
