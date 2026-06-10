import { ComponentFixture, TestBed } from '@angular/core/testing';

import { MediaImageComponent } from './media-image';
import { MediaImage } from '../../../models/tutorial/tutorial.model';

describe('MediaImageComponent', () => {
  let fixture: ComponentFixture<MediaImageComponent>;
  let component: MediaImageComponent;

  function set(image: MediaImage | null) {
    fixture.componentRef.setInput('image', image);
    fixture.detectChanges();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [MediaImageComponent] }).compileComponents();
    fixture = TestBed.createComponent(MediaImageComponent);
    component = fixture.componentInstance;
  });

  it('null : ne rend pas de figure', () => {
    set(null);
    expect((component as any).src()).toBe('');
    expect(fixture.nativeElement.querySelector('figure')).toBeNull();
  });

  it('expose url/srcset/width/height', () => {
    set({ url: 'x.webp', srcset: 'x 480w', width: 100, height: 50 });
    expect((component as any).src()).toBe('x.webp');
    expect((component as any).srcset()).toBe('x 480w');
    expect((component as any).width()).toBe(100);
    expect((component as any).height()).toBe(50);
  });

  it('caption trimée', () => {
    set({ url: 'x.webp', caption: '  Légende  ' });
    expect((component as any).caption()).toBe('Légende');
  });

  it('alt : explicite prioritaire sur caption', () => {
    set({ url: 'x.webp', alt: '  Alt  ', caption: 'Cap' });
    expect((component as any).alt()).toBe('Alt');
  });

  it('alt : fallback caption si alt vide', () => {
    set({ url: 'x.webp', alt: '   ', caption: 'Cap' });
    expect((component as any).alt()).toBe('Cap');
  });

  it('alt : vide si ni alt ni caption (décoratif)', () => {
    set({ url: 'x.webp' });
    expect((component as any).alt()).toBe('');
  });
});
