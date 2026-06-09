import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';

import { SunPickerComponent } from './sun-picker';

describe('SunPickerComponent', () => {
  let fixture: ComponentFixture<SunPickerComponent>;
  let component: SunPickerComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SunPickerComponent, TranslateModule.forRoot()],
    }).compileComponents();

    fixture = TestBed.createComponent(SunPickerComponent);
    component = fixture.componentInstance;
  });

  function setup(inputs?: { max?: number; disabled?: boolean }): void {
    if (inputs?.max !== undefined) {
      fixture.componentRef.setInput('max', inputs.max);
    }
    if (inputs?.disabled !== undefined) {
      fixture.componentRef.setInput('disabled', inputs.disabled);
    }
    fixture.detectChanges();
  }

  function sunButtons(): HTMLButtonElement[] {
    return Array.from(
      fixture.nativeElement.querySelectorAll('button.sp-sun'),
    ) as HTMLButtonElement[];
  }

  function group(): HTMLElement {
    return fixture.nativeElement.querySelector('.sp-suns') as HTMLElement;
  }

  /** Émet un keydown sur le radiogroup puis relance la détection. */
  function press(key: string): void {
    group().dispatchEvent(new KeyboardEvent('keydown', { key }));
    fixture.detectChanges();
  }

  it('crée le composant', () => {
    setup();
    expect(component).toBeTruthy();
  });

  it('rend max boutons et applique l état roving tabindex sur la valeur par défaut', () => {
    setup({ max: 3 });
    const buttons = sunButtons();
    expect(buttons.length).toBe(3);

    expect(buttons[0].getAttribute('aria-checked')).toBe('true');
    expect(buttons[0].getAttribute('tabindex')).toBe('0');
    expect(buttons[1].getAttribute('tabindex')).toBe('-1');
    expect(buttons[2].getAttribute('tabindex')).toBe('-1');
  });

  it('met à jour value au clic et applique .on à tous les boutons <= value', () => {
    setup({ max: 3 });
    const buttons = sunButtons();
    buttons[2].click();
    fixture.detectChanges();

    expect(component.value()).toBe(3);
    buttons.forEach((b) => expect(b.classList.contains('on')).toBe(true));
  });

  it('désactive les boutons et ignore les clics quand disabled', () => {
    setup({ max: 3, disabled: true });
    const buttons = sunButtons();
    buttons.forEach((b) => expect(b.disabled).toBe(true));

    buttons[2].click();
    fixture.detectChanges();
    expect(component.value()).toBe(1);
  });

  it('navigue au clavier (flèches, Home, End) en restant dans [1, max]', () => {
    setup({ max: 3 });

    press('ArrowLeft');
    expect(component.value()).toBe(1);

    press('ArrowRight');
    expect(component.value()).toBe(2);

    press('ArrowLeft');
    expect(component.value()).toBe(1);

    press('End');
    expect(component.value()).toBe(3);

    press('ArrowRight');
    expect(component.value()).toBe(3);

    press('Home');
    expect(component.value()).toBe(1);
  });

  it('affiche la clé de libellé correspondant à value', () => {
    setup({ max: 3 });

    press('ArrowRight');
    const label = fixture.nativeElement.querySelector('.sp-label') as HTMLElement;
    expect(component.value()).toBe(2);
    expect(label.textContent?.trim()).toBe('shared.ui.sunPicker.level2');
  });
});
