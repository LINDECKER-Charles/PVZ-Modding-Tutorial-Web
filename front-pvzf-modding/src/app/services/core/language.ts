import { computed, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { DOCUMENT, isPlatformBrowser } from '@angular/common';
import { Router, UrlSegment } from '@angular/router';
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
  textDirection,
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

  // Clés héritées (langue d'interface). Conservées comme source de migration douce
  // ET comme stockage canonique de l'interface : un seul point d'écriture (apply()).
  private static readonly STORAGE_KEY = 'lang';
  private static readonly EXPLICIT_KEY = 'lang-explicit';
  /**
   * Langue détectée à la 1re visite, figée ensuite. Sert UNIQUEMENT de défaut au
   * filtre de langue de CONTENU (via FilterPrefsService) ; découplée de l'interface.
   */
  private static readonly DETECTED_KEY = 'pvzf.lang.detected';

  private readonly translate = inject(TranslateService);
  private readonly i18n = inject(I18nService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  private readonly currentState = signal<string>(DEFAULT_LANGUAGE);
  public readonly current = computed(() => this.currentState());

  private readonly languagesState = signal<LanguageDto[]>([]);
  public readonly languages = computed(() => this.languagesState());

  /**
   * Langue détectée à la première visite (navigateur), calculée une seule fois
   * puis persistée et figée. Exposée pour servir de DÉFAUT au filtre de langue de
   * contenu. Indépendante de l'interface : changer l'UI ne la modifie jamais.
   */
  public detectedLang(): string {
    // SSR (robots, aperçus de liens) : aucune préférence visiteur, la langue de l'URL
    // fait foi — `/fr/forum` liste le contenu français, pas celui de la langue par défaut.
    if (!this.isBrowser) return this.currentState();

    const stored = canonicalLanguage(this.read(LanguageService.DETECTED_KEY));
    if (stored) return stored;

    // 1re visite : on fige la langue détectée (navigateur) pour les filtres.
    const detected = this.detect();
    this.write(LanguageService.DETECTED_KEY, detected);
    return detected;
  }

  /** Au moins un `translate.use()` effectué (catalogue chargé pour la langue courante). */
  private translationsApplied = false;

  constructor() {
    this.translate.addLangs([...SUPPORTED_LANGUAGES]);
    // Le fallback est sûr sur les deux plateformes : loader HTTP côté navigateur,
    // loader fichier (TranslateServerLoader) côté SSR — aucun fetch relatif serveur.
    this.translate.setFallbackLang(DEFAULT_LANGUAGE);
  }

  /**
   * Résolution initiale (APP_INITIALIZER). Priorité :
   * choix explicite persistant -> langue du navigateur -> repli.
   * La détection serveur a été retirée : elle réécrivait la langue après coup
   * (flash / changement intempestif). La résolution reste donc purement client.
   */
  public async init(): Promise<void> {
    if (!this.isBrowser) {
      // SSR : langue par défaut en attendant l'alignement sur l'URL (langGuard ->
      // alignToUrl), qui chargera le catalogue via le loader fichier.
      this.currentState.set(DEFAULT_LANGUAGE);
      return;
    }

    // Fige la langue détectée dès le 1er passage (défaut des filtres de contenu),
    // indépendamment du choix d'interface qui suit.
    this.detectedLang();

    const stored = canonicalLanguage(this.read(LanguageService.STORAGE_KEY));
    const explicit = this.read(LanguageService.EXPLICIT_KEY) === '1';

    if (stored && explicit) {
      // Choix explicite persistant : on attend son chargement (évite le flash de clés).
      await this.apply(stored, false);
    } else {
      const navLanguages = navigator.languages ?? [navigator.language];
      await this.apply(matchNavigatorLanguage(navLanguages), false);
    }

    this.i18n.getLanguages().subscribe({
      next: (langs) => this.languagesState.set(langs),
      error: () => {},
    });
  }

  /**
   * Langue déduite de l'environnement, sans persistance ni effet de bord :
   * navigateur ordonné côté client, repli neutre côté serveur.
   * Utilisée par le routage (`/:lang`) pour choisir le préfixe par défaut.
   */
  public detect(): string {
    if (!this.isBrowser) return DEFAULT_LANGUAGE;
    const navLanguages = navigator.languages ?? [navigator.language];
    return matchNavigatorLanguage(navLanguages);
  }

  /**
   * Aligne la langue active sur celle du segment `/:lang` de l'URL.
   * Appelé par le guard de langue : applique la traduction et persiste, mais ne
   * déclenche PAS de re-navigation (l'URL est déjà la bonne) pour éviter une boucle.
   */
  public async alignToUrl(code: string): Promise<void> {
    const lang = canonicalLanguage(code);
    if (!lang) return;

    // `<html lang>` reflète toujours l'URL (même si la langue active est déjà la bonne :
    // cas SSR où currentState part du défaut sans passer par apply()).
    this.setDocumentLanguage(lang);

    // SSR : même si la langue est déjà la bonne (cas du défaut), le catalogue n'a
    // peut-être jamais été chargé -> on force un apply() au premier passage.
    if (lang === this.currentState() && this.translationsApplied) return;

    // On ATTEND le chargement du catalogue : le guard de langue résout cette promesse
    // avant d'activer la route, donc `NavigationEnd` (et la résolution one-shot des
    // titres/meta SEO via `translate.get`) ne court jamais sur un catalogue vide.
    await this.apply(lang, false);

    if (this.auth.isLogged()) {
      this.i18n.updateUserLanguage(lang).subscribe({ error: () => {} });
    }
  }

  /** Changement explicite via le switcher : commute, persiste, synchronise le compte et re-navigue. */
  public setLanguage(code: string): void {
    const lang = canonicalLanguage(code);
    if (!lang || lang === this.currentState()) return;

    void this.apply(lang, true);
    this.renavigateToLanguage(lang);

    if (this.auth.isLogged()) {
      this.i18n.updateUserLanguage(lang).subscribe({ error: () => {} });
    }
  }

  /**
   * Re-navigue vers l'URL courante en remplaçant le 1er segment (langue),
   * en préservant le reste du chemin, les query params et le fragment.
   * No-op côté SSR / tant que le routeur n'a pas d'URL.
   */
  private renavigateToLanguage(lang: string): void {
    if (!this.isBrowser) return;

    const tree = this.router.parseUrl(this.router.url);
    const segments = tree.root.children['primary']?.segments ?? [];
    if (segments.length === 0) {
      void this.router.navigate(['/', lang]);
      return;
    }

    if (canonicalLanguage(segments[0].path)) {
      segments[0].path = lang;
    } else {
      segments.unshift(new UrlSegment(lang, {}));
    }

    void this.router.navigateByUrl(tree);
  }

  /** `<html lang>` + `<html dir>` (SEO / a11y), côté serveur comme navigateur. */
  private setDocumentLanguage(lang: string): void {
    const root = this.document.documentElement;
    root.setAttribute('lang', lang);
    root.setAttribute('dir', textDirection(lang));
  }

  /** Applique la langue (signal + `<html lang>` + chargement des traductions + persistance). */
  private async apply(lang: string, explicit: boolean): Promise<void> {
    this.currentState.set(lang);
    // `<html lang>` synchronisé côté SSR (SEO/a11y) comme côté navigateur.
    this.setDocumentLanguage(lang);

    if (this.isBrowser) {
      this.write(LanguageService.STORAGE_KEY, lang);
      if (explicit) {
        this.write(LanguageService.EXPLICIT_KEY, '1');
      }
    }

    // Chargement du catalogue sur les deux plateformes : HTTP côté navigateur,
    // lecture disque côté SSR (titres/meta traduits rendus côté serveur).
    this.translationsApplied = true;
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
