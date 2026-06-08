import { ApplicationConfig, provideBrowserGlobalErrorListeners, provideAppInitializer, provideZonelessChangeDetection, inject } from '@angular/core';
import { provideRouter, withInMemoryScrolling, withRouterConfig } from '@angular/router';
import { routes } from './app.routes';
import { provideClientHydration, withEventReplay } from '@angular/platform-browser';
import {provideHttpClient, withFetch, withInterceptors} from '@angular/common/http';
import {authInterceptor} from './core/interceptors/auth-interceptor';
import { provideTranslateService } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { LanguageService } from './services/core/language';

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
    provideClientHydration(withEventReplay()),
    provideHttpClient(
      withFetch(),
      withInterceptors([authInterceptor])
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
