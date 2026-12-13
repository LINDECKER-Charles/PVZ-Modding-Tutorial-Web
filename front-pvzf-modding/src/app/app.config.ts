import { ApplicationConfig, provideBrowserGlobalErrorListeners, provideAppInitializer, provideZonelessChangeDetection, inject } from '@angular/core';
import { provideRouter, withInMemoryScrolling, withRouterConfig } from '@angular/router';
import { routes } from './app.routes';
import { provideClientHydration, withEventReplay, withHttpTransferCacheOptions, withNoIncrementalHydration } from '@angular/platform-browser';
import {provideHttpClient, withFetch, withInterceptors} from '@angular/common/http';
import {authInterceptor} from './core/interceptors/auth-interceptor';
import { ssrApiOriginInterceptor } from './core/interceptors/ssr-api-origin.interceptor';
import { provideTranslateService } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { LanguageService } from './services/core/language';
import { provideSsrTransferWindow } from './services/core/ssr-transfer-window';

export const appConfig: ApplicationConfig = {
  providers: [
    // Zoneless : la CD n'est plus déclenchée par les ticks async patchés par Zone.js,
    // mais uniquement par les sources explicites (signals, async pipe, events template).
    // Prérequis satisfaits : app signal-first + OnPush généralisé.
    provideZonelessChangeDetection(),
    provideBrowserGlobalErrorListeners(),
    provideRouter(
      routes,
      // Indispensable au préfixe `/:lang` : sans cela les enfants à path non vide
      // n'héritent pas du param `lang` du parent, et `langChildGuard` le voit `null`
      // → redirection vers la même URL → boucle infinie. Cf. lang.guard.ts.
      withRouterConfig({ paramsInheritanceStrategy: 'always' }),
      withInMemoryScrolling({
        anchorScrolling: 'enabled',
        scrollPositionRestoration: 'enabled',
      })
    ),
    provideClientHydration(
      withEventReplay(),
      withNoIncrementalHydration(),
      // Toutes les requêtes portent withCredentials (authInterceptor) : Angular 22 les exclut
      // par défaut du cache de transfert, d'où un second appel de chaque API à l'hydratation.
      // Sûr ici : le SSR ne relaie jamais les cookies du visiteur, ses réponses sont anonymes.
      // À retirer si le SSR se met un jour à transmettre la session.
      // Les données propres au lecteur ainsi servies sont revalidées une fois la session
      // connue (SsrTransferWindow + reloadOnViewerChange({ ssrSnapshot })).
      withHttpTransferCacheOptions({ includeRequestsWithCredentials: true }),
    ),
    // Fenêtre alignée sur celle du cache de transfert (ouverte jusqu'à la 1re stabilité).
    provideSsrTransferWindow(),
    provideHttpClient(
      withFetch(),
      withInterceptors([authInterceptor, ssrApiOriginInterceptor])
    ),
    // Le fallback et le chargement sont déclenchés côté navigateur uniquement
    // (cf. LanguageService) : aucune requête de traduction pendant le SSR.
    provideTranslateService({
      loader: provideTranslateHttpLoader({
        prefix: '/assets/i18n/',
        suffix: '.json',
      }),
    }),
    // Résolution de la langue avant le 1er rendu interactif (browser-safe, cf. LanguageService).
    provideAppInitializer(() => inject(LanguageService).init()),
  ]
};
