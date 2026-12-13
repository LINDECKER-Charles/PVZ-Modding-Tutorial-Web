import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { SunRatingComponent } from './sun-rating';

describe('SunRatingComponent', () => {
  let fixture: ComponentFixture<SunRatingComponent>;
  let component: SunRatingComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SunRatingComponent, TranslateModule.forRoot()],
    }).compileComponents();

    fixture = TestBed.createComponent(SunRatingComponent);
    component = fixture.componentInstance;
  });

  /** Configure les inputs puis déclenche un cycle de détection. */
  function setup(value: number, max?: number): void {
    fixture.componentRef.setInput('value', value);
    if (max !== undefined) {
      fixture.componentRef.setInput('max', max);
    }
    fixture.detectChanges();
  }

  function suns(): number {
    return fixture.nativeElement.querySelectorAll('.sun').length;
  }

  function offSuns(): number {
    return fixture.nativeElement.querySelectorAll('.sun.is-off').length;
  }

  it('crée le composant', () => {
    setup(2);
    expect(component).toBeTruthy();
  });

  it('rend max soleils dont les indices au-dessus de value sont éteints', () => {
    setup(2, 3);
    expect(suns()).toBe(3);
    expect(offSuns()).toBe(1);
  });

  it('éteint le bon nombre de soleils selon value', () => {
    setup(3, 3);
    expect(offSuns()).toBe(0);

    setup(1, 3);
    expect(offSuns()).toBe(2);
  });

  it('clampe value dans [1, max] et arrondit', () => {
    setup(5, 3);
    expect(offSuns()).toBe(0);

    setup(0, 3);
    expect(offSuns()).toBe(2);

    setup(2.6, 3);
    expect(offSuns()).toBe(0);
  });

  it('rend autant d images que max', () => {
    setup(2, 5);
    expect(suns()).toBe(5);
  });

  it('rend des images décoratives (alt vide)', () => {
    setup(2, 3);
    const imgs = Array.from(
      fixture.nativeElement.querySelectorAll('.sun'),
    ) as HTMLImageElement[];
    expect(imgs.length).toBeGreaterThan(0);
    imgs.forEach((img) => expect(img.getAttribute('alt')).toBe(''));
  });

  it('porte role="img" : aria-label est interdit sur un span sans rôle (axe aria-prohibited-attr)', () => {
    setup(2, 3);
    const host = fixture.nativeElement.querySelector('.sun-rating') as HTMLElement;
    expect(host.getAttribute('role')).toBe('img');
    expect(host.getAttribute('aria-label')).toBeTruthy();
  });
});
