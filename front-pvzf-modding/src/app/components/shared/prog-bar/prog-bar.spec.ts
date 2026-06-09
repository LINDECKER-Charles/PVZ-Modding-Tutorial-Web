import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { ProgBarComponent } from './prog-bar';

describe('ProgBarComponent', () => {
  let fixture: ComponentFixture<ProgBarComponent>;
  let component: ProgBarComponent;

  const progbar = (): HTMLElement =>
    fixture.nativeElement.querySelector('.progbar');
  const fill = (): HTMLElement =>
    fixture.nativeElement.querySelector('.progbar-fill');

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ProgBarComponent, TranslateModule.forRoot()],
    }).compileComponents();

    fixture = TestBed.createComponent(ProgBarComponent);
    component = fixture.componentInstance;
  });

  it('crée le composant', () => {
    fixture.componentRef.setInput('value', 50);
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('reflète la valeur dans aria-valuenow et la largeur du remplissage', () => {
    fixture.componentRef.setInput('value', 50);
    fixture.detectChanges();

    expect(progbar().getAttribute('aria-valuenow')).toBe('50');
    expect(fill().style.width).toBe('50%');
  });

  it('borne la valeur à [0, 100]', () => {
    fixture.componentRef.setInput('value', 150);
    fixture.detectChanges();
    expect(progbar().getAttribute('aria-valuenow')).toBe('100');
    expect(fill().style.width).toBe('100%');

    fixture.componentRef.setInput('value', -10);
    fixture.detectChanges();
    expect(progbar().getAttribute('aria-valuenow')).toBe('0');
    expect(fill().style.width).toBe('0%');
  });

  it('arrondit la valeur', () => {
    fixture.componentRef.setInput('value', 33.6);
    fixture.detectChanges();
    expect(progbar().getAttribute('aria-valuenow')).toBe('34');
    expect(fill().style.width).toBe('34%');
  });

  it('utilise le libellé fourni sinon la clé i18n de repli', () => {
    fixture.componentRef.setInput('value', 50);
    fixture.detectChanges();
    expect(progbar().getAttribute('aria-label')).toBe(
      'shared.ui.progBar.label',
    );

    fixture.componentRef.setInput('label', 'Avancement');
    fixture.detectChanges();
    expect(progbar().getAttribute('aria-label')).toBe('Avancement');
  });
});
