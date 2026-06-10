import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LineChart } from './line-chart';
import { SeriesPoint } from '../chart.types';

describe('LineChart', () => {
  let fixture: ComponentFixture<LineChart>;
  let component: LineChart;

  const series: SeriesPoint[] = [
    { label: '01/05', value: 4 },
    { label: '02/05', value: 12 },
    { label: '03/05', value: 7 },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LineChart, TranslateModule.forRoot()],
    }).compileComponents();

    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      admin: {
        charts: {
          emptyLine: 'Chart, no data',
          lineSummary: 'total {{total}}, peak {{peak}} ({{label}})',
          lineEvolution: 'Trend over {{count}} points, {{summary}}',
        },
      },
    });
    translate.use('en');

    fixture = TestBed.createComponent(LineChart);
    component = fixture.componentInstance;
  });

  function svg(): SVGElement {
    return (fixture.nativeElement as HTMLElement).querySelector('svg')!;
  }

  it('should create', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('rend une polyline avec un point par donnée', () => {
    fixture.componentRef.setInput('points', series);
    fixture.detectChanges();
    const dots = svg().querySelectorAll('.dot');
    expect(dots.length).toBe(series.length);
    const polyline = svg().querySelector('.line')!.getAttribute('points')!;
    expect(polyline.split(' ').length).toBe(series.length);
    expect(polyline).not.toContain('NaN');
  });

  it('aria-label résume total et pic', () => {
    fixture.componentRef.setInput('points', series);
    fixture.detectChanges();
    const aria = svg().getAttribute('aria-label')!;
    expect(aria).toContain('total 23');
    expect(aria).toContain('02/05');
  });

  it('tableau vide → état neutre sans NaN ni polyline', () => {
    fixture.componentRef.setInput('points', []);
    fixture.detectChanges();
    expect(svg().querySelector('.line')).toBeNull();
    expect(svg().getAttribute('aria-label')).toContain('no data');
    expect(svg().innerHTML).not.toContain('NaN');
  });

  it('aire désactivable via fill=false', () => {
    fixture.componentRef.setInput('points', series);
    fixture.componentRef.setInput('fill', false);
    fixture.detectChanges();
    expect(svg().querySelector('.area')).toBeNull();
  });
});
