import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { GroupBars } from './group-bars';
import { ChartSeriesDef, MultiSeriesPoint } from '../chart.types';

describe('GroupBars', () => {
  let fixture: ComponentFixture<GroupBars>;
  let component: GroupBars;

  const series: ChartSeriesDef[] = [
    { key: 'topics', label: 'Sujets', tone: 'accent' },
    { key: 'comments', label: 'Commentaires', tone: 'info' },
  ];

  const groups: MultiSeriesPoint[] = [
    { label: 'Lun', values: [{ key: 'topics', value: 5 }, { key: 'comments', value: 8 }] },
    { label: 'Mar', values: [{ key: 'topics', value: 3 }, { key: 'comments', value: 12 }] },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [GroupBars, TranslateModule.forRoot()],
    }).compileComponents();

    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      admin: { charts: { emptyGroupBars: 'Grouped bar chart, no data' } },
    });
    translate.use('en');

    fixture = TestBed.createComponent(GroupBars);
    component = fixture.componentInstance;
  });

  function host(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('should create', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('rend groupes × séries barres', () => {
    fixture.componentRef.setInput('groups', groups);
    fixture.componentRef.setInput('series', series);
    fixture.detectChanges();
    expect(host().querySelectorAll('.bar').length).toBe(groups.length * series.length);
    expect(host().querySelectorAll('.cat-labels li').length).toBe(groups.length);
    expect(host().querySelector('svg')!.innerHTML).not.toContain('NaN');
  });

  it('légende interne par série + aria résumant les séries', () => {
    fixture.componentRef.setInput('groups', groups);
    fixture.componentRef.setInput('series', series);
    fixture.detectChanges();
    expect(host().querySelectorAll('.legend li').length).toBe(series.length);
    const aria = host().querySelector('[role="img"]')!.getAttribute('aria-label')!;
    expect(aria).toContain('Sujets');
    expect(aria).toContain('Commentaires');
  });

  it('données vides → aucune barre, aria neutre', () => {
    fixture.componentRef.setInput('groups', []);
    fixture.componentRef.setInput('series', series);
    fixture.detectChanges();
    expect(host().querySelectorAll('.bar').length).toBe(0);
    expect(host().querySelector('[role="img"]')!.getAttribute('aria-label')).toContain(
      'no data',
    );
  });
});
