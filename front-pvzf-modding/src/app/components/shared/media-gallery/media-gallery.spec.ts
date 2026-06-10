import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { MediaGalleryComponent } from './media-gallery';
import { MediaImage } from '../../../models/tutorial/tutorial.model';

describe('MediaGalleryComponent', () => {
  let fixture: ComponentFixture<MediaGalleryComponent>;
  let c: MediaGalleryComponent;

  const imgs: MediaImage[] = [
    { url: 'a.webp', alt: 'A' },
    { url: 'b.webp', caption: 'Cap B' },
    { url: 'c.webp' },
  ];

  function set(value: MediaImage[] | null | undefined) {
    fixture.componentRef.setInput('images', value);
    fixture.detectChanges();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MediaGalleryComponent, TranslateModule.forRoot()],
    }).compileComponents();
    fixture = TestBed.createComponent(MediaGalleryComponent);
    c = fixture.componentInstance;
  });

  it('filtre les entrées sans url', () => {
    set([{ url: 'a.webp' }, { url: '' } as MediaImage, null as never]);
    expect(c['items']().length).toBe(1);
  });

  it('hasMultiple selon le nombre d\'images', () => {
    set([imgs[0]]);
    expect(c['hasMultiple']()).toBeFalse();
    set(imgs);
    expect(c['hasMultiple']()).toBeTrue();
  });

  it('altFor : alt > caption > vide', () => {
    set(imgs);
    expect(c['altFor'](imgs[0])).toBe('A');
    expect(c['altFor'](imgs[1])).toBe('Cap B');
    expect(c['altFor'](imgs[2])).toBe('');
  });

  it('open / current / close', () => {
    set(imgs);
    c['open'](1);
    expect(c['current']()).toEqual(imgs[1]);
    c['close']();
    expect(c['current']()).toBeNull();
  });

  it('next / prev avec wrap-around', () => {
    set(imgs);
    c['open'](2);
    c['next']();
    expect(c['openIndex']()).toBe(0); // wrap
    c['prev']();
    expect(c['openIndex']()).toBe(2); // wrap arrière
  });

  it('step no-op si lightbox fermée', () => {
    set(imgs);
    c['next']();
    expect(c['openIndex']()).toBeNull();
  });

  it('onKeydown : Escape ferme, flèches naviguent', () => {
    set(imgs);
    c['open'](0);
    c['onKeydown'](new KeyboardEvent('keydown', { key: 'ArrowRight' }));
    expect(c['openIndex']()).toBe(1);
    c['onKeydown'](new KeyboardEvent('keydown', { key: 'ArrowLeft' }));
    expect(c['openIndex']()).toBe(0);
    c['onKeydown'](new KeyboardEvent('keydown', { key: 'Escape' }));
    expect(c['openIndex']()).toBeNull();
  });

  it('onKeydown ignoré si fermé', () => {
    set(imgs);
    c['onKeydown'](new KeyboardEvent('keydown', { key: 'ArrowRight' }));
    expect(c['openIndex']()).toBeNull();
  });
});
