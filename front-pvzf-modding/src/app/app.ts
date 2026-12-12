import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  inject,
  Injector,
  OnInit,
  signal,
} from '@angular/core';
import {
  ActivatedRoute,
  NavigationEnd,
  NavigationError,
  NavigationSkipped,
  Router,
  RouterOutlet,
} from '@angular/router';
import { NavBarComponent } from './components/misc/nav-bar/nav-bar.component';
import { FooterComponent } from './components/misc/footer/footer.component';
import { Theme } from './services/core/theme';
import { CommonModule } from '@angular/common';
import { MetaService } from './services/meta/meta.service';
import { ogLocale } from './services/meta/content-seo.service';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { filter, map, mergeMap, switchMap, take } from 'rxjs';
import { AuthService } from './services/request/auth.service';
import { ToastContainerComponent } from './services/toaster/toast-container.component';
import { siteConfig, buildSiteUrl, NOINDEX_ROBOTS } from './site.config';
import {
  canonicalLanguage,
  DEFAULT_LANGUAGE,
  SUPPORTED_LANGUAGES,
} from './models/i18n/i18n.model';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, NavBarComponent, FooterComponent, CommonModule, ToastContainerComponent, TranslateModule],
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
  private readonly translate = inject(TranslateService);

  constructor() {
    // Marqueur de testabilite : signale que l'hydratation client est terminee
    // et que la page est interactive. Les tests E2E attendent cet attribut
    // avant d'interagir (zoneless + SSR : avant ce point, les events sur le
    // HTML serveur sont perdus). Browser-only par construction (afterNextRender
    // ne s'execute jamais cote serveur).
    //
    // Le marqueur n'est pose qu'apres la PREMIERE fin de navigation : avec les
    // routes lazy (loadChildren), le premier rendu du root precede le
    // chargement du chunk de la page — un marqueur pose des afterNextRender
    // laisserait les tests interagir avec le formulaire SSR inerte, dont les
    // valeurs sont balayees a l'initialisation du composant route.
    const injector = inject(Injector);
    this.router.events
      .pipe(
        filter(
          (e) =>
            e instanceof NavigationEnd ||
            e instanceof NavigationSkipped ||
            e instanceof NavigationError,
        ),
        take(1),
      )
      .subscribe(() => {
        afterNextRender(
          () => document.documentElement.setAttribute('data-app-hydrated', ''),
          { injector },
        );
      });
  }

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
        mergeMap((route) => route.data),
        // Titres/descriptions par cles i18n, resolus dans la langue de l'URL.
        // translate.get attend la fin du chargement du catalogue (HTTP cote
        // navigateur, lecture disque cote SSR) : les meta traduits sont donc
        // presents dans le HTML rendu cote serveur.
        switchMap((data) => {
          const titleKey = data['titleKey'] as string | undefined;
          const descriptionKey =
            (data['descriptionKey'] as string | undefined) ?? 'seo.default.description';
          const keys = titleKey ? [titleKey, descriptionKey] : [descriptionKey];
          return this.translate
            .get(keys)
            .pipe(map((translations: Record<string, string>) => ({ data, translations })));
        }),
      )
      .subscribe(({ data, translations }) => {
        const lang = this.activeLanguage();
        const neutralPath = this.neutralPath(data['canonical']);
        const canonical = this.localizedUrl(lang, neutralPath);
        const indexable = data['robots'] !== NOINDEX_ROBOTS;
        // Pages de contenu (module/lecon/topic) : canonical, hreflang, OG et
        // JSON-LD sont poses par le composant detail via ContentSeoService, avec
        // les slugs reels par langue. Ici : seulement les replis (titre/robots).
        const contentSeo = data['contentSeo'] === true;

        const titleKey = data['titleKey'] as string | undefined;
        const descriptionKey =
          (data['descriptionKey'] as string | undefined) ?? 'seo.default.description';
        const title = titleKey
          ? `${translations[titleKey]} - ${siteConfig.name}`
          : siteConfig.name;
        const description = translations[descriptionKey];

        // Purge le JSON-LD de la page precedente (les pages contenu reposent le
        // leur apres chargement des donnees).
        this.metaService.clearJsonLd();

        this.metaService.updateTitle(title);
        this.metaService.updateDescription(description);
        this.metaService.updateRobots(data['robots']);

        this.metaService.updateOgTitle(title);
        this.metaService.updateOgDescription(description);
        this.metaService.updateOgType(data['ogType']);
        this.metaService.updateOgLocale(ogLocale(lang));
        this.metaService.updateShareImage(null);

        this.metaService.updateTwitterTitle(title);
        this.metaService.updateTwitterDescription(description);

        if (contentSeo) return;

        // Alternates hreflang : seulement pour les pages indexables. Valide pour
        // les pages statiques (meme chemin dans toutes les langues).
        if (indexable) {
          // Canonical SANS parametres (tri/recherche) : construit a partir du chemin
          // applicatif neutre ; une page paginee pose le sien (cf. TopicListComponent).
          this.metaService.updateCanonical(canonical);
          this.metaService.updateOgUrl(canonical);
          this.metaService.updateAlternates([
            ...SUPPORTED_LANGUAGES.map((code) => ({
              hreflang: code,
              href: this.localizedUrl(code, neutralPath),
            })),
            { hreflang: 'x-default', href: this.localizedUrl(DEFAULT_LANGUAGE, neutralPath) },
          ]);
          this.metaService.updateOgLocaleAlternates(
            SUPPORTED_LANGUAGES.filter((code) => code !== lang).map((code) => ogLocale(code)),
          );
        } else {
          // Page exclue de l'index (privee, 404) : aucun canonical vers une autre URL.
          this.metaService.removeCanonical();
          this.metaService.updateAlternates([]);
          this.metaService.updateOgLocaleAlternates([]);
        }
      });
  }

  /** Langue active deduite du 1er segment de l'URL (repli : defaut). */
  private activeLanguage(): string {
    const first = this.router.url.split(/[/?#]/).filter(Boolean)[0];
    return canonicalLanguage(first) ?? DEFAULT_LANGUAGE;
  }

  /** Chemin applicatif neutre (sans langue) deduit du canonical de route (buildSiteUrl(path)). */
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
