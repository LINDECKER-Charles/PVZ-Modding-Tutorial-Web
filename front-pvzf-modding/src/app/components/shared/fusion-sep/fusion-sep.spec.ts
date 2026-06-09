import { ComponentFixture, TestBed } from '@angular/core/testing';

import { FusionSepComponent } from './fusion-sep';

describe('FusionSepComponent', () => {
  let fixture: ComponentFixture<FusionSepComponent>;
  let component: FusionSepComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [FusionSepComponent],
    }).compileComponents();

    fixture = TestBed.createComponent(FusionSepComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('crée le composant', () => {
    expect(component).toBeTruthy();
  });

  it("expose le rôle de séparateur horizontal sur l'hôte", () => {
    const host = fixture.nativeElement as HTMLElement;
    expect(host.classList.contains('fusion-sep')).toBe(true);
    expect(host.getAttribute('role')).toBe('separator');
    expect(host.getAttribute('aria-orientation')).toBe('horizontal');
  });

  it('contient le yin-yang décoratif aria-hidden', () => {
    const yin = fixture.nativeElement.querySelector('span.yin');
    expect(yin).toBeTruthy();
    expect((yin as HTMLElement).getAttribute('aria-hidden')).toBe('true');
  });
});
