import { Component, PLATFORM_ID, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { RevealDirective, RevealVariant } from './reveal.directive';

/** Vue non typee de window pour stubber les API navigateur dans les tests. */
const win = window as unknown as {
  IntersectionObserver?: unknown;
  matchMedia: (query: string) => MediaQueryList;
};

type IoEntries = Array<Pick<IntersectionObserverEntry, 'isIntersecting'>>;

@Component({
  standalone: true,
  imports: [RevealDirective],
  template: `<section [appReveal]="variant()"><span>a</span><span>b</span></section>`,
})
class HostComponent {
  readonly variant = signal<RevealVariant | ''>('up');
}

describe('RevealDirective (fail-open)', () => {
  let originalIO: unknown;
  let originalMatchMedia: typeof window.matchMedia;

  function configure(platform: 'browser' | 'server', opts: {
    reducedMotion?: boolean;
    intersectionObserver?: boolean;
    inViewport?: boolean;
  } = {}): ComponentFixture<HostComponent> {
    const { reducedMotion = false, intersectionObserver = true, inViewport = false } = opts;

    originalIO = win.IntersectionObserver;
    originalMatchMedia = window.matchMedia;

    win.matchMedia = (q: string) => ({ matches: reducedMotion && q.includes('reduce') } as MediaQueryList);

    if (intersectionObserver) {
      win.IntersectionObserver = class {
        observe(): void { /* noop */ }
        disconnect(): void { /* noop */ }
      };
    } else {
      delete win.IntersectionObserver;
    }

    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [{ provide: PLATFORM_ID, useValue: platform }],
    });

    const fixture = TestBed.createComponent(HostComponent);
    // Force la position hors viewport sauf demande contraire.
    const el = fixture.nativeElement.querySelector('section') as HTMLElement;
    spyOn(el, 'getBoundingClientRect').and.returnValue(
      inViewport
        ? ({ top: 10, bottom: 50, left: 10, right: 50 } as DOMRect)
        : ({ top: 5000, bottom: 5050, left: 10, right: 50 } as DOMRect),
    );
    return fixture;
  }

  afterEach(() => {
    win.IntersectionObserver = originalIO;
    window.matchMedia = originalMatchMedia;
    TestBed.resetTestingModule();
  });

  function section(fixture: ComponentFixture<HostComponent>): HTMLElement {
    return fixture.nativeElement.querySelector('section');
  }

  it('SSR : ne masque jamais le contenu (fail-open)', () => {
    const fixture = configure('server');
    fixture.detectChanges();
    expect(section(fixture).style.opacity).toBe('');
  });

  it('prefers-reduced-motion : laisse le contenu visible', () => {
    const fixture = configure('browser', { reducedMotion: true });
    fixture.detectChanges();
    expect(section(fixture).style.opacity).toBe('');
  });

  it('sans IntersectionObserver : laisse le contenu visible', () => {
    const fixture = configure('browser', { intersectionObserver: false });
    fixture.detectChanges();
    expect(section(fixture).style.opacity).toBe('');
  });

  it('contenu déjà dans le viewport : pas de masquage (anti-flash)', () => {
    const fixture = configure('browser', { inViewport: true });
    fixture.detectChanges();
    expect(section(fixture).style.opacity).toBe('');
  });

  it('hors viewport : masque initialement avec translateY (variant up)', () => {
    const fixture = configure('browser');
    fixture.detectChanges();
    const el = section(fixture);
    expect(el.style.opacity).toBe('0');
    expect(el.style.transform).toContain('translateY');
  });

  it('variant stagger : masque les enfants, pas l hôte', () => {
    const fixture = configure('browser');
    fixture.componentInstance.variant.set('stagger');
    fixture.detectChanges();
    const el = section(fixture);
    const children = Array.from(el.children) as HTMLElement[];
    expect(el.style.opacity).toBe('');
    expect(children.every((ch) => ch.style.opacity === '0')).toBeTrue();
  });

  it('variant scale applique un transform scale', () => {
    const fixture = configure('browser');
    fixture.componentInstance.variant.set('scale');
    fixture.detectChanges();
    expect(section(fixture).style.transform).toContain('scale');
  });

  it('revealWithoutAnimation restaure les éléments masqués (fail-open GSAP)', () => {
    const fixture = configure('browser');
    fixture.detectChanges();
    const el = section(fixture);
    expect(el.style.opacity).toBe('0');

    const dir = fixture.debugElement
      .children[0].injector.get(RevealDirective);
    dir['revealWithoutAnimation']();
    expect(el.style.opacity).toBe('');
    expect(el.style.transform).toBe('');
  });

  it('resolvedVariant retombe sur up pour la valeur vide', () => {
    const fixture = configure('browser');
    fixture.componentInstance.variant.set('');
    fixture.detectChanges();
    const dir = fixture.debugElement.children[0].injector.get(RevealDirective);
    expect(dir['resolvedVariant']()).toBe('up');
  });

  describe('variantes de transform initiales', () => {
    function transformFor(variant: RevealVariant): string {
      const fixture = configure('browser');
      fixture.componentInstance.variant.set(variant);
      fixture.detectChanges();
      return section(fixture).style.transform;
    }

    it('down => translateY négatif', () => {
      expect(transformFor('down')).toContain('translateY(-');
    });

    it('left => translateX négatif', () => {
      expect(transformFor('left')).toContain('translateX(-');
    });

    it('right => translateX positif', () => {
      const t = transformFor('right');
      expect(t).toContain('translateX(');
      expect(t).not.toContain('translateX(-');
    });

    it('fade => pas de transform, juste opacity 0', () => {
      const fixture = configure('browser');
      fixture.componentInstance.variant.set('fade');
      fixture.detectChanges();
      const el = section(fixture);
      expect(el.style.opacity).toBe('0');
      expect(el.style.transform).toBe('');
    });
  });

  it('observe l hôte et déclenche play à l intersection (GSAP réel)', async () => {
    let ioCallback: ((entries: IoEntries) => void) | null = null;
    originalIO = win.IntersectionObserver;
    originalMatchMedia = window.matchMedia;
    win.matchMedia = () => ({ matches: false } as MediaQueryList);
    win.IntersectionObserver = class {
      constructor(cb: (entries: IoEntries) => void) {
        ioCallback = cb;
      }
      observe(): void {}
      disconnect(): void {}
    };

    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [{ provide: PLATFORM_ID, useValue: 'browser' }],
    });
    const fixture = TestBed.createComponent(HostComponent);
    spyOn(section(fixture), 'getBoundingClientRect').and.returnValue(
      { top: 5000, bottom: 5050, left: 10, right: 50 } as DOMRect,
    );
    fixture.detectChanges();

    const dir = fixture.debugElement.children[0].injector.get(RevealDirective);
    expect(ioCallback).not.toBeNull();

    expect(dir['played']).toBeFalse();
    ioCallback!([{ isIntersecting: true }]);
    // play() est déclenché : marque played et laisse GSAP (réel) animer hors zone.
    expect(dir['played']).toBeTrue();
    await new Promise<void>((r) => setTimeout(r, 50));
  });

  it('intersection non franchie : ne joue pas', () => {
    let ioCallback: ((entries: IoEntries) => void) | null = null;
    originalIO = win.IntersectionObserver;
    originalMatchMedia = window.matchMedia;
    win.matchMedia = () => ({ matches: false } as MediaQueryList);
    win.IntersectionObserver = class {
      constructor(cb: (entries: IoEntries) => void) { ioCallback = cb; }
      observe(): void {}
      disconnect(): void {}
    };
    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [{ provide: PLATFORM_ID, useValue: 'browser' }],
    });
    const fixture = TestBed.createComponent(HostComponent);
    spyOn(section(fixture), 'getBoundingClientRect').and.returnValue(
      { top: 5000, bottom: 5050, left: 10, right: 50 } as DOMRect,
    );
    fixture.detectChanges();
    const dir = fixture.debugElement.children[0].injector.get(RevealDirective);
    ioCallback!([{ isIntersecting: false }]);
    expect(dir['played']).toBeFalse();
  });

  it('play est idempotent (played garde)', async () => {
    const fixture = configure('browser');
    fixture.detectChanges();
    const dir = fixture.debugElement.children[0].injector.get(RevealDirective);
    dir['played'] = true;
    const disconnectSpy = jasmine.createSpy('disconnect');
    dir['observer'] = { disconnect: disconnectSpy } as unknown as IntersectionObserver;
    await dir['play']();
    expect(disconnectSpy).not.toHaveBeenCalled();
  });

  it('revealWithoutAnimation : variant stagger restaure les enfants', () => {
    const fixture = configure('browser');
    fixture.componentInstance.variant.set('stagger');
    fixture.detectChanges();
    const el = section(fixture);
    const children = Array.from(el.children) as HTMLElement[];
    expect(children[0].style.opacity).toBe('0');
    const dir = fixture.debugElement.children[0].injector.get(RevealDirective);
    dir['revealWithoutAnimation']();
    expect(children.every((ch) => ch.style.opacity === '')).toBeTrue();
  });

  it('ngOnDestroy déconnecte l observer', () => {
    const fixture = configure('browser');
    fixture.detectChanges();
    const dir = fixture.debugElement.children[0].injector.get(RevealDirective);
    expect(dir['observer']).not.toBeNull();
    const disconnect = spyOn(dir['observer']!, 'disconnect').and.callThrough();
    fixture.destroy();
    expect(disconnect).toHaveBeenCalled();
    expect(dir['observer']).toBeNull();
  });
});
