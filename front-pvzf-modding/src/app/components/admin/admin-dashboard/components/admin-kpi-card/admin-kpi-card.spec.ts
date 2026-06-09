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

  it('rend titre et valeur', () => {
    fixture.componentRef.setInput('title', 'Utilisateurs');
    fixture.componentRef.setInput('value', '42');
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Utilisateurs');
    expect(text).toContain('42');
  });

  it('valeurs par défaut icon/accent', () => {
    expect(component.icon).toBe('chart');
    expect(component.accent).toBe('violet');
  });

  it('affiche le hint quand fourni', () => {
    fixture.componentRef.setInput('title', 'T');
    fixture.componentRef.setInput('value', 'V');
    fixture.componentRef.setInput('hint', 'depuis hier');
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('depuis hier');
  });
});
