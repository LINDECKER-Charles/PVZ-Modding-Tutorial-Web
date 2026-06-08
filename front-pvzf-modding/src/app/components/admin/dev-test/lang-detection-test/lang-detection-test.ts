import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, PLATFORM_ID, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { isPlatformBrowser } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslateModule } from '@ngx-translate/core';

import { LanguageService } from '../../../../services/core/language';
import { I18nService } from '../../../../services/request/i18n/i18n.service';
import {
  DEFAULT_LANGUAGE,
  LanguageDto,
  NATIVE_NAMES,
  SUPPORTED_LANGUAGES,
  canonicalLanguage,
  matchNavigatorLanguage,
} from '../../../../models/i18n/i18n.model';

/**
 * Module de dev : inspecte la chaîne de résolution de la langue (cf. spec i18n §3 / §6.3).
 * Compare le résultat client (navigator) au verdict serveur (/api/i18n/detect, qui prend en
 * compte le claim `lang` + Accept-Language) et permet de simuler un navigator.languages arbitraire.
 */
@Component({
  selector: 'app-lang-detection-test',
  standalone: true,
  imports: [FormsModule, TranslateModule],
  templateUrl: './lang-detection-test.html',
  styleUrl: './lang-detection-test.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LangDetectionTest implements OnInit {

  private readonly language = inject(LanguageService);
  private readonly i18n = inject(I18nService);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private readonly destroyRef = inject(DestroyRef);

  public readonly current = this.language.current;
  public readonly supported = SUPPORTED_LANGUAGES;
  public readonly nativeName = (code: string): string => NATIVE_NAMES[code] ?? code;

  public readonly navigatorLanguages = signal<string[]>([]);
  public readonly navigatorMatch = signal<string>(DEFAULT_LANGUAGE);
  public readonly storedLang = signal<string | null>(null);
  public readonly explicitChoice = signal<boolean>(false);

  public readonly serverDetected = signal<string | null>(null);
  public readonly serverLoading = signal<boolean>(false);
  public readonly serverError = signal<boolean>(false);

  public readonly apiLanguages = signal<LanguageDto[]>([]);

  // Simulateur : liste façon navigator.languages (priorité par ordre, ';q=' ignoré).
  public readonly customInput = signal<string>('fr-CA,fr;q=0.9,en-US;q=0.8,zh-CN');
  public readonly customResult = computed<string>(() => {
    const list = this.customInput()
      .split(',')
      .map((p) => p.split(';')[0].trim())
      .filter((p) => p.length > 0);
    return list.length ? matchNavigatorLanguage(list) : DEFAULT_LANGUAGE;
  });

  public ngOnInit(): void {
    if (this.isBrowser) {
      const langs = navigator.languages?.length ? [...navigator.languages] : [navigator.language];
      this.navigatorLanguages.set(langs);
      this.navigatorMatch.set(matchNavigatorLanguage(langs));
      this.storedLang.set(this.read('lang'));
      this.explicitChoice.set(this.read('lang-explicit') === '1');
    }
    this.refreshServer();
    this.refreshLanguages();
  }

  public refreshServer(): void {
    this.serverLoading.set(true);
    this.serverError.set(false);
    this.i18n.detect().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (res) => {
        this.serverDetected.set(canonicalLanguage(res.language) ?? res.language);
        this.serverLoading.set(false);
      },
      error: () => {
        this.serverError.set(true);
        this.serverLoading.set(false);
      },
    });
  }

  public refreshLanguages(): void {
    this.i18n.getLanguages().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (langs) => this.apiLanguages.set(langs),
      error: () => {},
    });
  }

  public switchTo(code: string): void {
    this.language.setLanguage(code);
  }

  public onCustomInput(event: Event): void {
    this.customInput.set((event.target as HTMLInputElement).value);
  }

  private read(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }
}
