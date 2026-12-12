import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter, map, startWith } from 'rxjs/operators';
import { TranslateModule } from '@ngx-translate/core';

import { AdminNav } from '../admin-nav/admin-nav';

/** Libellé i18n du fil d'Ariane résolu depuis le segment d'URL admin actif. */
const SECTION_LABELS: Record<string, string> = {
  overview: 'admin.nav.overview',
  general: 'admin.nav.overview',
  analytics: 'admin.nav.analytics',
  users: 'admin.nav.users',
  user: 'admin.nav.users',
  moderation: 'admin.nav.moderation',
  reports: 'admin.nav.reports',
  contact: 'admin.nav.contact',
  'audit-logs': 'admin.nav.auditLog',
  mcp: 'admin.nav.mcp',
  'logs-download': 'admin.nav.logsDownload',
  storage: 'admin.nav.storage',
  'i18n-diagnostic': 'admin.nav.i18nDiagnostic',
  'dev-test': 'admin.nav.devTest',
};

@Component({
  selector: 'app-admin-layout',
  imports: [RouterOutlet, AdminNav, TranslateModule],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminLayout {
  private readonly router = inject(Router);

  /** URL courante, réévaluée à chaque navigation (init compris). */
  private readonly url = signal(this.router.url);

  /** Clé i18n de la section active pour le fil d'Ariane (null = racine). */
  public readonly sectionLabel = computed(() => {
    const segments = this.stripLang(this.url())
      .split('/')
      .filter((s) => s.length > 0);
    // ['admin', '<section>', …] → on cible le segment de section.
    const section = segments[0] === 'admin' ? segments[1] : segments[0];
    return section ? SECTION_LABELS[section] ?? null : null;
  });

  constructor() {
    this.router.events
      .pipe(
        filter((e): e is NavigationEnd => e instanceof NavigationEnd),
        map((e) => e.urlAfterRedirects),
        startWith(this.router.url),
        takeUntilDestroyed(),
      )
      .subscribe((url) => this.url.set(url));
  }

  /** Retire le préfixe de langue (`/<lang>/admin/...` → `/admin/...`). */
  private stripLang(url: string): string {
    const match = /^\/[^/?#]+(\/[^?#]*)?/.exec(url);
    const rest = match?.[1];
    return rest ? rest.replace(/[?#].*$/, '') : '/';
  }
}
