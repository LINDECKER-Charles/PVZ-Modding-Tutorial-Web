import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { Donut } from './donut';
import { DonutSlice } from '../chart.types';

describe('Donut', () => {
  let fixture: ComponentFixture<Donut>;
  let component: Donut;

  const slices: DonutSlice[] = [
    { label: 'Membres', value: 60, tone: 'accent' },
    { label: 'Modérateurs', value: 30, tone: 'info' },
    { label: 'Admins', value: 10, tone: 'warning' },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Donut, TranslateModule.forRoot()],
    }).compileComponents();

    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      admin: {
        charts: {
          emptyDonut: 'Distribution, no data',
          donutSummary: 'Distribution: {{parts}}',
        },
      },
    });
    translate.use('en');

    fixture = TestBed.createComponent(Donut);
    component = fixture.componentInstance;
  });

  function host(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('should create', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('rend un segment par part non nulle', () => {
    fixture.componentRef.setInput('slices', slices);
    fixture.detectChanges();
    expect(host().querySelectorAll('.segment').length).toBe(slices.length);
  });

  it('centre affiche le total et aria décrit les pourcentages', () => {
    fixture.componentRef.setInput('slices', slices);
    fixture.detectChanges();
    expect(host().querySelector('.donut-center strong')!.textContent).toContain('100');
    const aria = host().querySelector('[role="img"]')!.getAttribute('aria-label')!;
    expect(aria).toContain('Membres 60%');
    expect(aria).toContain('Admins 10%');
  });

  it('centerLabel surcharge le total', () => {
    fixture.componentRef.setInput('slices', slices);
    fixture.componentRef.setInput('centerLabel', '1.2k');
    fixture.detectChanges();
    expect(host().querySelector('.donut-center strong')!.textContent).toContain('1.2k');
  });

  it('total nul → aucun segment, pas de NaN', () => {
    fixture.componentRef.setInput('slices', [
      { label: 'A', value: 0, tone: 'neutral' },
    ] as DonutSlice[]);
    fixture.detectChanges();
    expect(host().querySelectorAll('.segment').length).toBe(0);
    expect(host().querySelector('svg')!.innerHTML).not.toContain('NaN');
    expect(host().querySelector('.track')).not.toBeNull();
  });

  it('légende interne masquée par défaut, visible via showLegend', () => {
    fixture.componentRef.setInput('slices', slices);
    fixture.detectChanges();
    expect(host().querySelector('.donut-legend')).toBeNull();
    fixture.componentRef.setInput('showLegend', true);
    fixture.detectChanges();
    expect(host().querySelectorAll('.donut-legend li').length).toBe(slices.length);
  });
});
