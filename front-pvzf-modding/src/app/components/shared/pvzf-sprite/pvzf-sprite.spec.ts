import { ComponentFixture, TestBed } from '@angular/core/testing';

import { PvzfSpriteComponent } from './pvzf-sprite';
import { PVZF_SPRITES, spriteSources } from './pvzf-sprites';

describe('PvzfSpriteComponent', () => {
  let fixture: ComponentFixture<PvzfSpriteComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [PvzfSpriteComponent] }).compileComponents();
    fixture = TestBed.createComponent(PvzfSpriteComponent);
    fixture.componentRef.setInput('name', 'sun');
    fixture.detectChanges();
  });

  it('rend un <picture> avec sources AVIF + WebP et fallback PNG', () => {
    const picture = fixture.nativeElement.querySelector('picture');
    expect(picture).not.toBeNull();
    const sources = picture.querySelectorAll('source');
    expect(sources.length).toBe(2);
    expect(sources[0].getAttribute('type')).toBe('image/avif');
    expect(sources[1].getAttribute('type')).toBe('image/webp');
    const img = picture.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('src')).toBe('assets/pvzf/sun.png');
  });

  it('construit les srcsets selon la convention {base}.{w}.{ext}, descripteur borné à la largeur intrinsèque', () => {
    // sun : widths [96, 192, 288, 480], source 304px -> la variante 480 est annoncée 304w.
    const avif = fixture.nativeElement.querySelector('source[type="image/avif"]');
    expect(avif.getAttribute('srcset')).toBe(
      'assets/pvzf/sun.96.avif 96w, assets/pvzf/sun.192.avif 192w, assets/pvzf/sun.288.avif 288w, assets/pvzf/sun.480.avif 304w',
    );
    const webp = fixture.nativeElement.querySelector('source[type="image/webp"]');
    expect(webp.getAttribute('srcset')).toBe(
      'assets/pvzf/sun.96.webp 96w, assets/pvzf/sun.192.webp 192w, assets/pvzf/sun.288.webp 288w, assets/pvzf/sun.480.webp 304w',
    );
  });

  it('réserve le ratio avec les dimensions intrinsèques du registre (anti-CLS)', () => {
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('width')).toBe('304');
    expect(img.getAttribute('height')).toBe('255');
  });

  it('displaySize : attributs width/height mis à l\'échelle (parité avec l\'ancien markup, surchargeable CSS)', () => {
    // sun 304x255, displaySize 32 -> height = round(32 * 255 / 304) = 27.
    fixture.componentRef.setInput('displaySize', 32);
    fixture.detectChanges();
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('width')).toBe('32');
    expect(img.getAttribute('height')).toBe('27');
  });

  it('décoratif par défaut : alt="" + aria-hidden="true" sur l\'hôte', () => {
    const host = fixture.nativeElement as HTMLElement;
    expect(host.getAttribute('aria-hidden')).toBe('true');
    const img = host.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('alt')).toBe('');
  });

  it('alt non vide : image porteuse de sens, pas de aria-hidden', () => {
    fixture.componentRef.setInput('alt', 'Soleil');
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.hasAttribute('aria-hidden')).toBeFalse();
    expect((host.querySelector('img') as HTMLImageElement).getAttribute('alt')).toBe('Soleil');
  });

  it('défauts : loading="lazy" et fetchpriority absent', () => {
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('loading')).toBe('lazy');
    expect(img.hasAttribute('fetchpriority')).toBeFalse();
  });

  it('propage loading="eager" et fetchpriority="high"', () => {
    fixture.componentRef.setInput('loading', 'eager');
    fixture.componentRef.setInput('fetchpriority', 'high');
    fixture.detectChanges();
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('loading')).toBe('eager');
    expect(img.getAttribute('fetchpriority')).toBe('high');
  });

  it('sizes dérivé de displaySize', () => {
    fixture.componentRef.setInput('displaySize', 32);
    fixture.detectChanges();
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('sizes')).toBe('32px');
  });

  it('sizes explicite prioritaire sur displaySize', () => {
    fixture.componentRef.setInput('displaySize', 32);
    fixture.componentRef.setInput('sizes', '(min-width: 768px) 96px, 48px');
    fixture.detectChanges();
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('sizes')).toBe('(min-width: 768px) 96px, 48px');
  });

  it('sans sizes ni displaySize : sizes = largeur intrinsèque', () => {
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('sizes')).toBe('304px');
  });

  it('imgClass propagée à l\'<img>', () => {
    fixture.componentRef.setInput('imgClass', 'nav-logo');
    fixture.detectChanges();
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.classList.contains('nav-logo')).toBeTrue();
  });
});

describe('spriteSources', () => {
  it('descripteurs égaux aux widths quand la source est assez large', () => {
    const { avifSrcset, webpSrcset, fallbackSrc } = spriteSources(
      PVZF_SPRITES['mascotte-idle'],
    );
    // mascotte-idle : 1024px, set complet -> aucun descripteur borné.
    expect(webpSrcset).toContain('assets/pvzf/mascotte-idle.768.webp 768w');
    expect(avifSrcset).toContain('assets/pvzf/mascotte-idle.96.avif 96w');
    expect(fallbackSrc).toBe('assets/pvzf/mascotte-idle.png');
  });

  it('borne le descripteur de la variante 480 des sources étroites', () => {
    // arrow : source 208px, le fichier .480 existe mais fait 208px réels.
    const { webpSrcset } = spriteSources(PVZF_SPRITES['arrow']);
    expect(webpSrcset).toBe(
      'assets/pvzf/arrow.96.webp 96w, assets/pvzf/arrow.192.webp 192w, assets/pvzf/arrow.480.webp 208w',
    );
  });
});
