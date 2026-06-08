import { computed, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';

import { I18nService } from '../request/i18n/i18n.service';
import { AuthService } from '../request/auth.service';
import {
  canonicalLanguage,
  DEFAULT_LANGUAGE,
  LanguageDto,
  matchNavigatorLanguage,
  SUPPORTED_LANGUAGES,
} from '../../models/i18n/i18n.model';

/**
 * Pilote la langue d'interface : résolution au démarrage (même chaîne de priorité
 * que le backend), commutation à chaud et persistance (localStorage + compte).
 * SSR-safe : aucune requête HTTP côté serveur (cf. Theme / AuthService).
 */
@Injectable({
  providedIn: 'root',
})
export class LanguageService {

  private static readonly STORAGE_KEY = 'lang';
  private static readonly EXPLICIT_KEY = 'lang-explicit';

  private readonly translate = inject(TranslateService);
  private readonly i18n = inject(I18nService);
  private readonly auth = inject(AuthService);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  private readonly currentState = signal<string>(DEFAULT_LANGUAGE);
  public readonly current = computed(() => this.currentState());

  private readonly languagesState = signal<LanguageDto[]>([]);
  public readonly languages = computed(() => this.languagesState());

  constructor() {
    this.translate.addLangs([...SUPPORTED_LANGUAGES]);
    // Fallback déclenché uniquement côté navigateur pour éviter tout fetch durant le SSR.
    if (this.isBrowser) {
      this.translate.setFallbackLang(DEFAULT_LANGUAGE);
    }
  }

  /**
   * Résolution initiale (APP_INITIALIZER). Priorité (cf. spec §6.3) :
   * choix explicite persistant -> navigateur -> serveur (/detect : compte connecté
   * via claim, sinon Accept-Language) -> repli.
   */
  public async init(): Promise<void> {
    if (!this.isBrowser) {
      this.currentState.set(DEFAULT_LANGUAGE); // SSR : pas de HTTP, pas de translate.use
      return;
    }

    const stored = canonicalLanguage(this.read(LanguageService.STORAGE_KEY));
    const explicit = this.read(LanguageService.EXPLICIT_KEY) === '1';

    if (stored && explicit) {
      // Choix explicite persistant : on attend son chargement (évite le flash de clés).
      await this.apply(stored, false);
    } else {
      const navLanguages = navigator.languages ?? [navigator.language];
      await this.apply(matchNavigatorLanguage(navLanguages), false);

      // Le serveur tranche (filet de sécurité + préférence de compte via claim `lang`).
      this.i18n.detect().subscribe({
        next: (res) => {
          const lang = canonicalLanguage(res.language);
          if (lang && lang !== this.currentState()) {
            void this.apply(lang, false);
          }
        },
        error: () => {},
      });
    }

    this.i18n.getLanguages().subscribe({
      next: (langs) => this.languagesState.set(langs),
      error: () => {},
    });
  }

  /** Changement explicite via le switcher : commute, persiste et synchronise le compte. */
  public setLanguage(code: string): void {
    const lang = canonicalLanguage(code);
    if (!lang || lang === this.currentState()) return;

    void this.apply(lang, true);

    if (this.auth.isLogged()) {
      this.i18n.updateUserLanguage(lang).subscribe({ error: () => {} });
    }
  }

  /** Applique la langue (signal + chargement des traductions + persistance). */
  private async apply(lang: string, explicit: boolean): Promise<void> {
    this.currentState.set(lang);

    if (!this.isBrowser) return;

    this.write(LanguageService.STORAGE_KEY, lang);
    if (explicit) {
      this.write(LanguageService.EXPLICIT_KEY, '1');
    }

    await firstValueFrom(this.translate.use(lang));
  }

  private read(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  private write(key: string, value: string): void {
    try {
      localStorage.setItem(key, value);
    } catch {
      /* stockage indisponible (mode privé) : on ignore */
    }
  }
}
