import { DOCUMENT, isPlatformBrowser } from '@angular/common';
import { Injectable, PLATFORM_ID, computed, effect, inject, signal } from '@angular/core';

export type ThemeMode = 'light' | 'dark';

const STORAGE_KEY = 'app-theme';

@Injectable({ providedIn: 'root' })
export class Theme {
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);

  public readonly themeModeSignal = signal<ThemeMode>(this.resolveInitialTheme());
  public readonly isDark = computed(() => this.themeModeSignal() === 'dark');

  private previousMode: ThemeMode | null = null;
  private transitionTimeout: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    effect(() => {
      if (!isPlatformBrowser(this.platformId)) return;

      const mode = this.themeModeSignal();
      const root = this.document.documentElement;

      if (this.previousMode !== null && this.previousMode !== mode) {
        const prefersReduced =
          this.document.defaultView?.matchMedia?.('(prefers-reduced-motion: reduce)').matches;

        if (!prefersReduced) {
          root.classList.add('theme-transitioning');
          if (this.transitionTimeout) clearTimeout(this.transitionTimeout);
          this.transitionTimeout = setTimeout(() => {
            root.classList.remove('theme-transitioning');
            this.transitionTimeout = null;
          }, 450);
        }
      }

      root.classList.toggle('dark', mode === 'dark');
      root.setAttribute('data-theme', mode);
      this.document.defaultView?.localStorage?.setItem(STORAGE_KEY, mode);
      this.previousMode = mode;
    });
  }

  public updateThemeMode(): void {
    this.themeModeSignal.update((mode) => (mode === 'light' ? 'dark' : 'light'));
  }

  public setThemeMode(mode: ThemeMode): void {
    this.themeModeSignal.set(mode);
  }

  private resolveInitialTheme(): ThemeMode {
    if (!isPlatformBrowser(this.platformId)) return 'light';

    const stored = this.document.defaultView?.localStorage?.getItem(STORAGE_KEY);
    if (stored === 'light' || stored === 'dark') return stored;

    const prefersDark = this.document.defaultView?.matchMedia?.('(prefers-color-scheme: dark)').matches;
    return prefersDark ? 'dark' : 'light';
  }
}
