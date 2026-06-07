import { isPlatformBrowser } from '@angular/common';
import {
  AfterViewInit,
  Directive,
  ElementRef,
  inject,
  Input,
  NgZone,
  OnDestroy,
  PLATFORM_ID,
} from '@angular/core';

export type RevealVariant = 'up' | 'down' | 'left' | 'right' | 'fade' | 'scale' | 'stagger';

/**
 * Lazily loaded GSAP instance, shared across all directives.
 * Avoids re-importing GSAP per element.
 */
let gsapPromise: Promise<typeof import('gsap').gsap> | null = null;
function loadGsap() {
  if (!gsapPromise) {
    gsapPromise = import('gsap').then((m) => m.gsap);
  }
  return gsapPromise;
}

/**
 * Reveal-on-scroll directive.
 *
 * Usage:
 *   <section appReveal>...</section>
 *   <section appReveal="up" [revealDelay]="0.1">...</section>
 *   <div appReveal="stagger" [revealStagger]="0.08">... children ...</div>
 *
 * Runs once per element (enters viewport → animate in). Respects
 * `prefers-reduced-motion` and is SSR-safe.
 */
@Directive({
  selector: '[appReveal]',
  standalone: true,
})
export class RevealDirective implements AfterViewInit, OnDestroy {
  @Input('appReveal') variant: RevealVariant | '' = 'up';
  @Input() revealDelay: number = 0;
  @Input() revealDuration: number = 0.6;
  @Input() revealStagger: number = 0.08;
  @Input() revealDistance: number = 24;

  private readonly platformId = inject(PLATFORM_ID);
  private readonly zone = inject(NgZone);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  private observer: IntersectionObserver | null = null;
  private played = false;

  public ngAfterViewInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;

    const prefersReduced =
      window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    if (prefersReduced) return;

    // Content already in the viewport was painted by SSR and kept through
    // hydration. Hiding it here (opacity 0) and only revealing it after the
    // async GSAP import resolves causes a flash and makes interactive content
    // (toggles, buttons) appear deferred. Leave above-the-fold elements as-is
    // and only animate what the user will scroll to.
    if (this.isInViewport()) return;

    this.applyInitialStyles();

    this.zone.runOutsideAngular(() => {
      this.observer = new IntersectionObserver(
        (entries) => {
          for (const entry of entries) {
            if (entry.isIntersecting) {
              this.play();
              break;
            }
          }
        },
        { rootMargin: '0px 0px -8% 0px', threshold: 0.08 },
      );
      this.observer.observe(this.host.nativeElement);
    });
  }

  public ngOnDestroy(): void {
    this.observer?.disconnect();
    this.observer = null;
  }

  private applyInitialStyles(): void {
    const el = this.host.nativeElement;
    const variant = this.resolvedVariant();

    if (variant === 'stagger') {
      const children = Array.from(el.children) as HTMLElement[];
      for (const child of children) {
        child.style.opacity = '0';
        child.style.transform = `translateY(${this.revealDistance * 0.6}px)`;
        child.style.willChange = 'opacity, transform';
      }
      return;
    }

    el.style.opacity = '0';
    el.style.willChange = 'opacity, transform';
    switch (variant) {
      case 'up':
        el.style.transform = `translateY(${this.revealDistance}px)`;
        break;
      case 'down':
        el.style.transform = `translateY(-${this.revealDistance}px)`;
        break;
      case 'left':
        el.style.transform = `translateX(-${this.revealDistance}px)`;
        break;
      case 'right':
        el.style.transform = `translateX(${this.revealDistance}px)`;
        break;
      case 'scale':
        el.style.transform = `scale(0.96)`;
        break;
      case 'fade':
      default:
        break;
    }
  }

  private async play(): Promise<void> {
    if (this.played) return;
    this.played = true;
    this.observer?.disconnect();

    const el = this.host.nativeElement;
    const variant = this.resolvedVariant();
    const gsap = await loadGsap();

    this.zone.runOutsideAngular(() => {
      if (variant === 'stagger') {
        const children = Array.from(el.children) as HTMLElement[];
        gsap.to(children, {
          opacity: 1,
          y: 0,
          duration: this.revealDuration,
          stagger: this.revealStagger,
          delay: this.revealDelay,
          ease: 'power3.out',
          clearProps: 'transform,will-change',
          onComplete: () => {
            for (const child of children) {
              child.style.willChange = '';
            }
          },
        });
        return;
      }

      gsap.to(el, {
        opacity: 1,
        x: 0,
        y: 0,
        scale: 1,
        duration: this.revealDuration,
        delay: this.revealDelay,
        ease: 'power3.out',
        clearProps: 'transform,will-change',
        onComplete: () => {
          el.style.willChange = '';
        },
      });
    });
  }

  private resolvedVariant(): RevealVariant {
    return this.variant === '' ? 'up' : this.variant;
  }

  private isInViewport(): boolean {
    const rect = this.host.nativeElement.getBoundingClientRect();
    const vh = window.innerHeight || document.documentElement.clientHeight;
    const vw = window.innerWidth || document.documentElement.clientWidth;
    return rect.top < vh && rect.bottom > 0 && rect.left < vw && rect.right > 0;
  }
}
