import { isPlatformBrowser } from '@angular/common';
import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  PLATFORM_ID,
} from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

type Gsap = typeof import('gsap').gsap;

/**
 * GSAP + plugins chargés à la demande (chunk lazy partagé avec reveal/home) :
 * un import statique ramènerait gsap, ScrollTrigger et ScrollToPlugin dans le
 * bundle initial dès que ce composant est référencé.
 */
let gsapPromise: Promise<Gsap> | null = null;
function loadGsap(): Promise<Gsap> {
  if (!gsapPromise) {
    gsapPromise = Promise.all([
      import('gsap'),
      import('gsap/ScrollTrigger'),
      import('gsap/ScrollToPlugin'),
    ]).then(([{ gsap }, { ScrollTrigger }, { ScrollToPlugin }]) => {
      gsap.registerPlugin(ScrollTrigger, ScrollToPlugin);
      return gsap;
    });
  }
  return gsapPromise;
}

@Component({
  selector: 'app-hero-elem',
  imports: [TranslateModule],
  templateUrl: './hero-elem.html',
  styleUrl: './hero-elem.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HeroElem implements AfterViewInit {

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly destroyRef = inject(DestroyRef);
  private readonly platformId = inject(PLATFORM_ID);

  private ctx: ReturnType<Gsap['context']> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => this.ctx?.revert());
  }

  async ngAfterViewInit(): Promise<void> {
    if (!isPlatformBrowser(this.platformId)) return;

    let gsap: Gsap;
    try {
      gsap = await loadGsap();
    } catch {
      // Fail-open : le hero est authoré visible, les animations sont un
      // enrichissement. Chunk GSAP indisponible => contenu statique intact.
      return;
    }

    // Scope toutes les animations au sous-arbre du composant : revert() au
    // destroy nettoie timelines et tweens infinis (float repeat:-1).
    this.ctx = gsap.context(() => {

      // 1. Intro
      const tl = gsap.timeline();

      tl.from('.base-layer', {
        opacity: 0,
        scale: 1.1,
        duration: 1.2,
        ease: 'power2.out'
      });

      tl.from('.layer', {
        opacity: 0,
        y: 40,
        stagger: 0.15,
        duration: 0.8,
        ease: 'power3.out'
      }, "-=0.8");

      // 2. Float (yPercent uniquement, ne touche pas y)
      gsap.utils.toArray<Element>('.layer').forEach((layer, i) => {
        gsap.to(layer, {
          yPercent: 2 + i,
          duration: 4 + i,
          repeat: -1,
          yoyo: true,
          ease: "sine.inOut"
        });
      });

      // 3. Camera
      gsap.fromTo('.hero',
        {scale: 1.03},
        {
          scale: 1,
          duration: 1.5,
          ease: 'power2.out'
        }
      );
    }, this.host.nativeElement);
  }

  public async scrollToSection(): Promise<void> {
    let gsap: Gsap;
    try {
      gsap = await loadGsap();
    } catch {
      // Fail-open : scroll natif si le chunk GSAP est indisponible.
      document.querySelector('#reward')?.scrollIntoView({ behavior: 'smooth' });
      return;
    }

    gsap.to('.hero', {
      opacity: 0.8,
      scale: 0.98,
      duration: 0.3
    });

    gsap.to(window, {
      duration: 1,
      scrollTo: { y: '#reward' },
      ease: 'power2.out'
    });
  }
}
