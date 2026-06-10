import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { Sparkline } from './sparkline';

describe('Sparkline', () => {
  let fixture: ComponentFixture<Sparkline>;
  let component: Sparkline;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Sparkline, TranslateModule.forRoot()],
    }).compileComponents();

    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      admin: { charts: { trend: 'Trend', trendEmpty: 'Trend, no data' } },
    });
    translate.use('en');

    fixture = TestBed.createComponent(Sparkline);
    component = fixture.componentInstance;
  });

  function svg(): SVGElement {
    return (fixture.nativeElement as HTMLElement).querySelector('svg')!;
  }

  it('should create', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('rend une polyline avec un point par valeur', () => {
    fixture.componentRef.setInput('values', [1, 4, 2, 8, 5]);
    fixture.detectChanges();
    const points = svg().querySelector('.line')!.getAttribute('points')!;
    expect(points.split(' ').length).toBe(5);
    expect(points).not.toContain('NaN');
  });

  it('valeurs vides → pas de ligne, aria neutre', () => {
    fixture.componentRef.setInput('values', []);
    fixture.detectChanges();
    expect(svg().querySelector('.line')).toBeNull();
    expect(svg().getAttribute('aria-label')).toContain('no data');
  });

  it('max=0 (toutes valeurs nulles) → ligne au sol sans NaN', () => {
    fixture.componentRef.setInput('values', [0, 0, 0]);
    fixture.detectChanges();
    const points = svg().querySelector('.line')!.getAttribute('points')!;
    expect(points).not.toContain('NaN');
  });
});
