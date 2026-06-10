import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
} from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import { ScrollToPlugin } from 'gsap/ScrollToPlugin';

gsap.registerPlugin(ScrollTrigger);
gsap.registerPlugin(ScrollToPlugin);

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

  private ctx: gsap.Context | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => this.ctx?.revert());
  }

  ngAfterViewInit(): void {

    // Scope toutes les animations au sous-arbre du composant : revert() au
    // destroy nettoie timelines et tweens infinis (float repeat:-1).
    this.ctx = gsap.context(() => {

      // =========================
      // 🎬 1. INTRO (safe)
      // =========================

      const tl = gsap.timeline();

      tl.from('.base-layer', {
        opacity: 0,
        scale: 1.1,
        duration: 1.2,
        ease: 'power2.out'
      });

      tl.from('.layer', {
        opacity: 0,
        y: 40, // ⚠️ temporaire uniquement
        stagger: 0.15,
        duration: 0.8,
        ease: 'power3.out'
      }, "-=0.8");

      // =========================
      // 🌊 2. FLOAT (SANS toucher y)
      // =========================

      gsap.utils.toArray<Element>('.layer').forEach((layer, i) => {
        gsap.to(layer, {
          yPercent: 2 + i, // 🔥 IMPORTANT → pas y
          duration: 4 + i,
          repeat: -1,
          yoyo: true,
          ease: "sine.inOut"
        });
      });

      // =========================
      // 🎥 4. CAMERA (safe)
      // =========================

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

  public scrollToSection() {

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
