import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { NavBarComponent } from './components/misc/nav-bar/nav-bar.component';
import { FooterComponent } from './components/misc/footer/footer.component';
import { Theme } from './services/core/theme';
import { CommonModule } from '@angular/common';
import { MetaService } from './services/meta/meta.service';
import { filter, map, mergeMap } from 'rxjs';
import { AuthService } from './services/request/auth.service';
import { ToastContainerComponent } from './services/toaster/toast-container.component';
import { siteConfig, buildSiteUrl } from './site.config';
import {
  canonicalLanguage,
  DEFAULT_LANGUAGE,
  SUPPORTED_LANGUAGES,
} from './models/i18n/i18n.model';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, NavBarComponent, FooterComponent, CommonModule, ToastContainerComponent],
  templateUrl: './app.html',
  styleUrl: './app.css',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class App implements OnInit {
  protected readonly title = signal(siteConfig.name);
  public theme = inject(Theme);

  private readonly metaService = inject(MetaService);
  private readonly router = inject(Router);
  private readonly auth: AuthService = inject(AuthService);
  private readonly activatedRoute = inject(ActivatedRoute);

  async ngOnInit() {
    this.auth.ensureSession().subscribe({
      error: (err) => {
        console.error('Init auth failed', err);
      }
    });

    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        map(() => this.activatedRoute),
        map((route) => {
          while (route.firstChild) route = route.firstChild;
          return route;
        }),
        filter((route) => route.outlet === 'primary'),
        mergeMap((route) => route.data)
      )
      .subscribe((event) => {
        const lang = this.activeLanguage();
        const neutralPath = this.neutralPath(event['canonical']);
        const canonical = this.localizedUrl(lang, neutralPath);

        this.metaService.updateTitle(event['title'] ?? siteConfig.name);
        this.metaService.updateDescription(event['description']);
        this.metaService.updateCanonical(canonical);
        this.metaService.updateRobots(event['robots']);

        this.metaService.updateOgTitle(event['ogTitle']);
        this.metaService.updateOgDescription(event['ogDescription']);
        this.metaService.updateOgImage(event['ogImage']);
        this.metaService.updateOgUrl(canonical);
        this.metaService.updateOgType(event['ogType']);

        // Alternates hreflang : seulement pour les pages indexables.
        if (event['robots'] !== 'noindex, nofollow') {
          this.metaService.updateAlternates([
            ...SUPPORTED_LANGUAGES.map((code) => ({
              hreflang: code,
              href: this.localizedUrl(code, neutralPath),
            })),
            { hreflang: 'x-default', href: this.localizedUrl(DEFAULT_LANGUAGE, neutralPath) },
          ]);
        } else {
          this.metaService.updateAlternates([]);
        }
      });
  }

  /** Langue active déduite du 1er segment de l'URL (repli : défaut). */
  private activeLanguage(): string {
    const first = this.router.url.split(/[/?#]/).filter(Boolean)[0];
    return canonicalLanguage(first) ?? DEFAULT_LANGUAGE;
  }

  /** Chemin applicatif neutre (sans langue) déduit du `canonical` de route (`buildSiteUrl(path)`). */
  private neutralPath(canonical: string | undefined): string {
    if (!canonical) return '';
    const path = canonical.startsWith(siteConfig.siteUrl)
      ? canonical.slice(siteConfig.siteUrl.length)
      : canonical;
    return path.replace(/^\/+|\/+$/g, '');
  }

  private localizedUrl(lang: string, neutralPath: string): string {
    return buildSiteUrl(neutralPath ? `/${lang}/${neutralPath}` : `/${lang}`);
  }
}
