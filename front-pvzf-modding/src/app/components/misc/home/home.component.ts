import { isPlatformBrowser } from '@angular/common';
import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  OnInit,
  PLATFORM_ID,
} from '@angular/core';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { buildSiteUrl, siteConfig } from '../../../site.config';
import { AuthService } from '../../../services/request/auth.service';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { MetaService } from '../../../services/meta/meta.service';
import { organizationId, siteOrganization } from '../../../services/meta/content-seo.service';
import { LanguageService } from '../../../services/core/language';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { InnerHtmlDirective } from '../../../directives/inner-html.directive';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [RouterModule, TranslateModule, LocLinkPipe, PvzfSpriteComponent, InnerHtmlDirective],
  templateUrl: './home.component.html',
  styleUrl: './home.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomeComponent implements OnInit, AfterViewInit {
  protected readonly appName = siteConfig.name;
  protected readonly auth = inject(AuthService);

  private readonly platformId = inject(PLATFORM_ID);
  private readonly host = inject(ElementRef<HTMLElement>);
  private readonly destroyRef = inject(DestroyRef);
  private readonly metaService = inject(MetaService);
  private readonly languageService = inject(LanguageService);

  private cleanup: (() => void) | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => this.cleanup?.());
  }

  ngOnInit(): void {
    const lang = this.languageService.current();
    const siteUrl = buildSiteUrl('/');
    const langUrl = buildSiteUrl(`/${lang}`);

    this.metaService.setJsonLd('home-website', {
      '@context': 'https://schema.org',
      '@type': 'WebSite',
      '@id': buildSiteUrl('/#website'),
      name: siteConfig.name,
      url: siteUrl,
      inLanguage: lang,
      publisher: { '@id': organizationId() },
      potentialAction: {
        '@type': 'SearchAction',
        target: {
          '@type': 'EntryPoint',
          urlTemplate: `${langUrl}/search?q={search_term_string}`,
        },
        'query-input': 'required name=search_term_string',
      },
    });

    this.metaService.setJsonLd('home-organization', {
      '@context': 'https://schema.org',
      ...siteOrganization(),
    });
  }

  public async ngAfterViewInit(): Promise<void> {
    if (!isPlatformBrowser(this.platformId)) return;

    const prefersReduced = window.matchMedia?.(
      '(prefers-reduced-motion: reduce)',
    ).matches;
    if (prefersReduced) return;

    const [{ gsap }, { ScrollTrigger }] = await Promise.all([
      import('gsap'),
      import('gsap/ScrollTrigger'),
    ]);
    gsap.registerPlugin(ScrollTrigger);

    const root = this.host.nativeElement as HTMLElement;

    const ctx = gsap.context(() => {
      const heroItems = root.querySelectorAll('[data-anim-item]');
      const heroCard = root.querySelector('[data-anim-card]');
      const features = root.querySelectorAll('[data-anim-feature]');
      const cta = root.querySelector('[data-anim="cta"]');

      const intro = gsap.timeline({ defaults: { ease: 'power3.out' } });

      if (heroItems.length) {
        intro.from(heroItems, {
          opacity: 0,
          y: 24,
          duration: 0.65,
          stagger: 0.08,
        });
      }

      if (heroCard) {
        intro.from(
          heroCard,
          {
            opacity: 0,
            x: 36,
            duration: 0.8,
          },
          '-=0.5',
        );

        const listItems = (heroCard as HTMLElement).querySelectorAll(
          '.hero-card-list li',
        );
        if (listItems.length) {
          intro.from(
            listItems,
            {
              opacity: 0,
              x: 12,
              duration: 0.4,
              stagger: 0.08,
            },
            '-=0.4',
          );
        }
      }

      if (features.length) {
        gsap.from(features, {
          opacity: 0,
          y: 32,
          duration: 0.7,
          stagger: 0.12,
          ease: 'power3.out',
          scrollTrigger: {
            trigger: features[0] as Element,
            start: 'top 85%',
            toggleActions: 'play none none reverse',
          },
        });
      }

      if (cta) {
        gsap.from(cta, {
          opacity: 0,
          y: 32,
          duration: 0.7,
          ease: 'power3.out',
          scrollTrigger: {
            trigger: cta,
            start: 'top 90%',
            toggleActions: 'play none none reverse',
          },
        });
      }
    }, root);

    this.cleanup = () => {
      ctx.revert();
      ScrollTrigger.getAll().forEach((st) => st.kill());
    };
  }
}
