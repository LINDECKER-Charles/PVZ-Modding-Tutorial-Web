import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AdminKpiCard } from './admin-kpi-card';

describe('AdminKpiCard', () => {
  let fixture: ComponentFixture<AdminKpiCard>;
  let component: AdminKpiCard;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [AdminKpiCard] }).compileComponents();
    fixture = TestBed.createComponent(AdminKpiCard);
    component = fixture.componentInstance;
  });

  it('rend libellé et valeur', () => {
    fixture.componentRef.setInput('label', 'Utilisateurs');
    fixture.componentRef.setInput('value', '42');
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Utilisateurs');
    expect(text).toContain('42');
  });

  it('rend le sprite décoratif (alt vide) quand fourni', () => {
    fixture.componentRef.setInput('label', 'L');
    fixture.componentRef.setInput('value', 'V');
    fixture.componentRef.setInput('sprite', 'plant');
    fixture.detectChanges();
    const img = (fixture.nativeElement as HTMLElement).querySelector('img.adm-kpi__icon') as HTMLImageElement | null;
    expect(img).toBeTruthy();
    expect(img?.getAttribute('src')).toBe('assets/pvzf/plant.png');
    expect(img?.getAttribute('alt')).toBe('');
  });

  it('mappe le ton sur le modificateur charte', () => {
    fixture.componentRef.setInput('label', 'L');
    fixture.componentRef.setInput('value', 'V');
    fixture.componentRef.setInput('tone', 'danger');
    fixture.detectChanges();
    expect(component['toneClass']()).toBe('is-danger');
    expect((fixture.nativeElement as HTMLElement).querySelector('.adm-kpi.is-danger')).toBeTruthy();
  });

  it('ton accent → aucun modificateur', () => {
    fixture.componentRef.setInput('label', 'L');
    fixture.componentRef.setInput('value', 'V');
    fixture.detectChanges();
    expect(component['toneClass']()).toBe('');
  });
});
