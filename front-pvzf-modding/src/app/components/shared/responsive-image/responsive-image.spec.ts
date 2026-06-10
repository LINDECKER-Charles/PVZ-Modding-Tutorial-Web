import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ResponsiveImageComponent } from './responsive-image';

describe('ResponsiveImageComponent', () => {
  let fixture: ComponentFixture<ResponsiveImageComponent>;
  let component: ResponsiveImageComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [ResponsiveImageComponent] }).compileComponents();
    fixture = TestBed.createComponent(ResponsiveImageComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('src', 'a.webp');
    fixture.componentRef.setInput('alt', 'Alt');
    fixture.detectChanges();
  });

  it('rend un simple <img> sans srcset', () => {
    expect(fixture.nativeElement.querySelector('picture')).toBeNull();
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('src')).toBe('a.webp');
    expect(img.getAttribute('alt')).toBe('Alt');
    expect((component as any).hasSrcset()).toBeFalse();
  });

  it('rend un <picture> + source quand srcset fourni', () => {
    fixture.componentRef.setInput('srcset', 'a.webp 480w, b.webp 960w');
    fixture.componentRef.setInput('width', 960);
    fixture.componentRef.setInput('height', 540);
    fixture.detectChanges();
    expect((component as any).hasSrcset()).toBeTrue();
    expect(fixture.nativeElement.querySelector('picture source')).not.toBeNull();
    const img = fixture.nativeElement.querySelector('img') as HTMLImageElement;
    expect(img.getAttribute('width')).toBe('960');
    expect(img.getAttribute('height')).toBe('540');
  });

  it('srcset vide (espaces) traité comme absent', () => {
    fixture.componentRef.setInput('srcset', '   ');
    fixture.detectChanges();
    expect((component as any).hasSrcset()).toBeFalse();
  });
});
