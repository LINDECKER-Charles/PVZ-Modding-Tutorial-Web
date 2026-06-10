import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { BarsH } from './bars-h';
import { BarItem } from '../chart.types';

describe('BarsH', () => {
  let fixture: ComponentFixture<BarsH>;
  let component: BarsH;

  const items: BarItem[] = [
    { label: 'Français', value: 320 },
    { label: 'English', value: 160 },
    { label: 'Español', value: 80 },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BarsH, TranslateModule.forRoot()],
    }).compileComponents();

    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      admin: { charts: { emptyBarsH: 'Horizontal bar chart, no data' } },
    });
    translate.use('en');

    fixture = TestBed.createComponent(BarsH);
    component = fixture.componentInstance;
  });

  function host(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('should create', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('rend une ligne par item, barre max à 100%', () => {
    fixture.componentRef.setInput('items', items);
    fixture.detectChanges();
    const rows = host().querySelectorAll('.bar-row');
    expect(rows.length).toBe(items.length);
    const firstFill = host().querySelector('.bar-fill') as HTMLElement;
    expect(firstFill.style.width).toBe('100%');
  });

  it('affiche meta et tronque les labels longs', () => {
    fixture.componentRef.setInput('items', [
      { label: 'This is an extremely long endpoint label that overflows', value: 9, meta: 'GET' },
    ] as BarItem[]);
    fixture.componentRef.setInput('maxLabel', 12);
    fixture.detectChanges();
    expect(host().querySelector('.bar-meta')!.textContent).toContain('GET');
    expect(host().querySelector('.bar-label')!.textContent).toContain('…');
  });

  it('aria résume les valeurs', () => {
    fixture.componentRef.setInput('items', items);
    fixture.detectChanges();
    const aria = host().querySelector('[role="img"]')!.getAttribute('aria-label')!;
    expect(aria).toContain('Français 320');
  });

  it('items vide → aucune barre', () => {
    fixture.componentRef.setInput('items', []);
    fixture.detectChanges();
    expect(host().querySelectorAll('.bar-row').length).toBe(0);
    expect(host().querySelector('[role="img"]')!.getAttribute('aria-label')).toContain(
      'no data',
    );
  });
});
