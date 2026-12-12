import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { OverlayContainer } from '@angular/cdk/overlay';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { SelectComponent } from './select.component';
import { SelectItem } from './select.model';

const FRUITS: SelectItem<string>[] = [
  { value: 'apple', label: 'Apple' },
  { value: 'banana', label: 'Banana' },
  { value: 'blueberry', label: 'Blueberry' },
  { value: 'cherry', label: 'Cherry', disabled: true },
  { value: 'date', label: 'Date' },
  { value: 'elder', label: 'Elderberry' },
];

@Component({
  standalone: true,
  imports: [SelectComponent, ReactiveFormsModule],
  template: `
    <label id="fruit-label">
      <span class="label-text">Fruit</span>
      <app-select
      ariaLabelledby="fruit-label"
      [options]="options()"
      [searchable]="searchable()"
      [placeholder]="placeholder()"
      [formControl]="control"
      (selectionChange)="picked.push($event)"
      />
    </label>
    <button type="button" id="outside">outside</button>
  `,
})
class ReactiveHostComponent {
  public readonly options = signal<SelectItem<string>[]>(FRUITS);
  public readonly searchable = signal(false);
  public readonly placeholder = signal<string | undefined>('Pick one');
  public readonly control = new FormControl<string | null>('banana');
  public readonly picked: string[] = [];
}

@Component({
  standalone: true,
  imports: [SelectComponent, FormsModule],
  template: `<app-select ariaLabel="Size" [options]="sizes" [(ngModel)]="size" />`,
})
class NgModelHostComponent {
  public readonly sizes: SelectItem<number>[] = [
    { value: 20, label: '20' },
    { value: 50, label: '50' },
  ];
  public size = 50;
}

@Component({
  standalone: true,
  imports: [SelectComponent],
  template: `<app-select ariaLabel="Mode" [options]="modes" [(value)]="mode" />`,
})
class ModelHostComponent {
  public readonly modes: SelectItem<string | null>[] = [
    { value: null, label: 'None' },
    {
      label: 'Modes',
      options: [
        { value: 'a', label: 'Alpha', icon: 'flag' },
        { value: 'b', label: 'Beta', sprite: 'book' },
      ],
    },
  ];
  public readonly mode = signal<string | null>(null);
}

describe('SelectComponent', () => {
  let overlay: HTMLElement;

  function key(target: Element, keyName: string, init: KeyboardEventInit = {}): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key: keyName, bubbles: true, cancelable: true, ...init });
    target.dispatchEvent(event);
    return event;
  }

  const listbox = () => overlay.querySelector<HTMLElement>('[role="listbox"]');
  const options = () => Array.from(overlay.querySelectorAll<HTMLElement>('[role="option"]'));
  const optionLabels = () => options().map((o) => o.textContent?.trim());

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ReactiveHostComponent, NgModelHostComponent, ModelHostComponent, TranslateModule.forRoot()],
    }).compileComponents();
    overlay = TestBed.inject(OverlayContainer).getContainerElement();
  });

  describe('formulaire réactif', () => {
    let fixture: ComponentFixture<ReactiveHostComponent>;
    let host: ReactiveHostComponent;
    let trigger: HTMLButtonElement;

    const render = () => fixture.detectChanges();
    const activeId = () => trigger.getAttribute('aria-activedescendant');
    const activeLabel = () => overlay.querySelector(`[id="${activeId()}"]`)?.textContent?.trim();

    beforeEach(() => {
      fixture = TestBed.createComponent(ReactiveHostComponent);
      host = fixture.componentInstance;
      render();
      trigger = fixture.nativeElement.querySelector('[role="combobox"]');
    });

    afterEach(() => fixture.destroy());

    it('rend un combobox fermé, nommé, affichant la valeur du contrôle', () => {
      expect(trigger.tagName).toBe('BUTTON');
      expect(trigger.getAttribute('type')).toBe('button');
      expect(trigger.getAttribute('aria-haspopup')).toBe('listbox');
      expect(trigger.getAttribute('aria-expanded')).toBe('false');
      expect(trigger.getAttribute('aria-labelledby')).toBe('fruit-label');
      expect(trigger.hasAttribute('aria-controls')).toBeFalse();
      expect(trigger.textContent).toContain('Banana');
      expect(listbox()).toBeNull();
    });

    it('affiche le placeholder quand aucune option ne correspond', () => {
      host.control.setValue(null);
      render();
      expect(trigger.querySelector('.is-placeholder')?.textContent?.trim()).toBe('Pick one');
    });

    it('un clic ouvre le listbox dans l\'overlay, option choisie active et sélectionnée', () => {
      trigger.click();
      render();
      expect(trigger.getAttribute('aria-expanded')).toBe('true');
      expect(listbox()).not.toBeNull();
      expect(trigger.getAttribute('aria-controls')).toBe(listbox()!.id);
      expect(listbox()!.getAttribute('aria-labelledby')).toBe('fruit-label');
      expect(optionLabels()).toEqual(['Apple', 'Banana', 'Blueberry', 'Cherry', 'Date', 'Elderberry']);
      expect(options()[1].getAttribute('aria-selected')).toBe('true');
      expect(options()[0].getAttribute('aria-selected')).toBe('false');
      expect(options()[3].getAttribute('aria-disabled')).toBe('true');
      expect(activeLabel()).toBe('Banana');
    });

    it('flèches, Home/End et pages déplacent l\'option active en sautant les désactivées', () => {
      key(trigger, 'ArrowDown');
      render();
      expect(trigger.getAttribute('aria-expanded')).toBe('true');
      expect(activeLabel()).toBe('Banana');

      key(trigger, 'ArrowDown');
      key(trigger, 'ArrowDown');
      render();
      expect(activeLabel()).toBe('Date');

      key(trigger, 'ArrowUp');
      render();
      expect(activeLabel()).toBe('Blueberry');

      key(trigger, 'End');
      render();
      expect(activeLabel()).toBe('Elderberry');
      key(trigger, 'ArrowDown');
      render();
      expect(activeLabel()).toBe('Elderberry');

      key(trigger, 'Home');
      render();
      expect(activeLabel()).toBe('Apple');
      key(trigger, 'PageDown');
      render();
      expect(activeLabel()).toBe('Elderberry');
      key(trigger, 'PageUp');
      render();
      expect(activeLabel()).toBe('Apple');
    });

    it('Home / End ouvrent sur la première / dernière option', () => {
      key(trigger, 'End');
      render();
      expect(activeLabel()).toBe('Elderberry');
    });

    it('Entrée valide l\'option active, ferme, rend le focus et notifie', () => {
      trigger.focus();
      key(trigger, 'Enter');
      render();
      key(trigger, 'ArrowDown');
      const enter = key(trigger, 'Enter');
      render();
      expect(enter.defaultPrevented).toBeTrue();
      expect(host.control.value).toBe('blueberry');
      expect(host.picked).toEqual(['blueberry']);
      expect(host.control.touched).toBeTrue();
      expect(trigger.getAttribute('aria-expanded')).toBe('false');
      expect(listbox()).toBeNull();
      expect(document.activeElement).toBe(trigger);
      expect(trigger.textContent).toContain('Blueberry');
    });

    it('Espace ouvre puis valide', () => {
      key(trigger, ' ');
      render();
      key(trigger, 'ArrowUp');
      key(trigger, ' ');
      render();
      expect(host.control.value).toBe('apple');
    });

    it('Échap ferme sans changer la valeur et stoppe la propagation', () => {
      const parentSpy = jasmine.createSpy('parentKeydown');
      fixture.nativeElement.addEventListener('keydown', parentSpy);
      trigger.focus();
      key(trigger, 'ArrowDown');
      render();
      key(trigger, 'ArrowDown');
      parentSpy.calls.reset();
      key(trigger, 'Escape');
      render();
      expect(parentSpy).not.toHaveBeenCalled();
      expect(host.control.value).toBe('banana');
      expect(host.picked).toEqual([]);
      expect(trigger.getAttribute('aria-expanded')).toBe('false');
      expect(document.activeElement).toBe(trigger);
    });

    it('Alt+Bas ouvre, Alt+Haut valide', () => {
      key(trigger, 'ArrowDown', { altKey: true });
      render();
      expect(trigger.getAttribute('aria-expanded')).toBe('true');
      key(trigger, 'ArrowUp');
      key(trigger, 'ArrowUp', { altKey: true });
      render();
      expect(host.control.value).toBe('apple');
      expect(trigger.getAttribute('aria-expanded')).toBe('false');
    });

    it('Tab valide l\'option active sans bloquer la tabulation', () => {
      key(trigger, 'ArrowDown');
      render();
      key(trigger, 'ArrowDown');
      const tab = key(trigger, 'Tab');
      render();
      expect(tab.defaultPrevented).toBeFalse();
      expect(host.control.value).toBe('blueberry');
      expect(trigger.getAttribute('aria-expanded')).toBe('false');
    });

    it('saisie rapide : ouvre, cycle sur une lettre répétée, cherche une chaîne', () => {
      key(trigger, 'b');
      render();
      expect(trigger.getAttribute('aria-expanded')).toBe('true');
      expect(activeLabel()).toBe('Blueberry'); // part de Banana (sélectionnée) : suivante en « b »

      key(trigger, 'b');
      render();
      expect(activeLabel()).toBe('Banana');

      key(trigger, 'Escape');
      render();
      key(trigger, 'e');
      key(trigger, 'l');
      render();
      expect(activeLabel()).toBe('Elderberry');
    });

    it('saisie rapide : le tampon repart de zéro après la pause', () => {
      jasmine.clock().install();
      jasmine.clock().mockDate(new Date(2026, 0, 1));
      try {
        key(trigger, 'd');
        render();
        expect(activeLabel()).toBe('Date');
        jasmine.clock().tick(800);
        key(trigger, 'a');
        render();
        expect(activeLabel()).toBe('Apple');
      } finally {
        jasmine.clock().uninstall();
      }
    });

    it('un clic sur une option la sélectionne ; une option désactivée est ignorée', () => {
      trigger.click();
      render();
      options()[3].click();
      render();
      expect(host.control.value).toBe('banana');
      expect(listbox()).not.toBeNull();

      options()[4].click();
      render();
      expect(host.control.value).toBe('date');
      expect(listbox()).toBeNull();
    });

    it('le survol à la souris déplace l\'option active', () => {
      trigger.click();
      render();
      options()[4].dispatchEvent(new PointerEvent('pointermove', { bubbles: true }));
      render();
      expect(activeLabel()).toBe('Date');
    });

    it('un clic à l\'extérieur ferme le panneau sans sélection', () => {
      trigger.click();
      render();
      const outside: HTMLElement = fixture.nativeElement.querySelector('#outside');
      outside.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
      outside.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      render();
      expect(trigger.getAttribute('aria-expanded')).toBe('false');
      expect(host.control.value).toBe('banana');
    });

    it('le libellé englobant ouvre puis referme le panneau', () => {
      const labelText: HTMLElement = fixture.nativeElement.querySelector('.label-text');
      labelText.click();
      render();
      expect(listbox()).not.toBeNull();
      labelText.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
      labelText.click();
      render();
      expect(listbox()).toBeNull();
      expect(host.control.value).toBe('banana');
    });

    it('un second clic sur le déclencheur referme', () => {
      trigger.click();
      render();
      trigger.click();
      render();
      expect(listbox()).toBeNull();
    });

    it('setValue du contrôle met à jour l\'affichage sans émettre selectionChange', () => {
      host.control.setValue('date');
      render();
      expect(trigger.textContent).toContain('Date');
      expect(host.picked).toEqual([]);
    });

    it('options chargées après la valeur : le libellé suit', () => {
      host.options.set([]);
      host.control.setValue('apple');
      render();
      expect(trigger.querySelector('.is-placeholder')).not.toBeNull();
      host.options.set(FRUITS);
      render();
      expect(trigger.textContent).toContain('Apple');
    });

    it('contrôle désactivé : déclencheur désactivé, pas d\'ouverture', () => {
      host.control.disable();
      render();
      expect(trigger.disabled).toBeTrue();
      expect(fixture.nativeElement.querySelector('app-select').classList).toContain('is-disabled');
      trigger.click();
      key(trigger, 'ArrowDown');
      render();
      expect(listbox()).toBeNull();
    });

    it('requis + invalide + touché : aria-invalid, aria-required et classe d\'état', () => {
      host.control.setValidators(Validators.required);
      host.control.setValue(null);
      render();
      expect(trigger.getAttribute('aria-required')).toBe('true');
      expect(trigger.hasAttribute('aria-invalid')).toBeFalse();

      host.control.markAsTouched();
      render();
      expect(trigger.getAttribute('aria-invalid')).toBe('true');
      expect(fixture.nativeElement.querySelector('app-select').classList).toContain('is-invalid');
    });

    it('le blur du déclencheur fermé marque le contrôle touché', () => {
      trigger.dispatchEvent(new FocusEvent('blur'));
      expect(host.control.touched).toBeTrue();
    });

    describe('avec filtre', () => {
      beforeEach(() => {
        host.searchable.set(true);
        render();
      });

      const filter = () => overlay.querySelector<HTMLInputElement>('input[role="combobox"]')!;

      it('ouvre avec le champ de filtre focalisé portant aria-activedescendant', async () => {
        trigger.click();
        render();
        await fixture.whenStable();
        render();
        expect(document.activeElement).toBe(filter());
        expect(filter().getAttribute('aria-controls')).toBe(listbox()!.id);
        expect(filter().getAttribute('aria-activedescendant')).toBe(options()[1].id);
        expect(trigger.hasAttribute('aria-activedescendant')).toBeFalse();
      });

      it('filtre la liste, active la première option et valide à l\'Entrée', async () => {
        trigger.click();
        render();
        await fixture.whenStable();
        render();
        filter().value = 'berry';
        filter().dispatchEvent(new Event('input'));
        render();
        expect(optionLabels()).toEqual(['Blueberry', 'Elderberry']);
        key(filter(), 'ArrowDown');
        key(filter(), 'Enter');
        render();
        expect(host.control.value).toBe('elder');
        expect(document.activeElement).toBe(trigger);
      });

      it('aucun résultat : message d\'état, pas de listbox', async () => {
        trigger.click();
        render();
        await fixture.whenStable();
        render();
        filter().value = 'zzz';
        filter().dispatchEvent(new Event('input'));
        render();
        expect(listbox()).toBeNull();
        expect(overlay.querySelector('[role="status"]')?.textContent).toContain('shared.select.noResults');
      });

      it('une lettre tapée sur le déclencheur fermé amorce le filtre', async () => {
        key(trigger, 'a');
        render();
        await fixture.whenStable();
        render();
        expect(filter().value).toBe('a');
        expect(optionLabels()).toEqual(['Apple', 'Banana', 'Date']);
        expect(filter().getAttribute('aria-activedescendant')).toBe(options()[0].id);
      });

      it('Home / End restent au champ (curseur) ; Échap ferme et rend le focus', async () => {
        trigger.click();
        render();
        await fixture.whenStable();
        render();
        expect(key(filter(), 'Home').defaultPrevented).toBeFalse();
        key(filter(), 'Escape');
        render();
        expect(listbox()).toBeNull();
        expect(document.activeElement).toBe(trigger);
      });
    });
  });

  it('labelKey traduit, repli sur label quand la clé manque au catalogue', () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { categories: { entraide: 'Help' } });
    translate.use('en');
    const fixture = TestBed.createComponent(ReactiveHostComponent);
    fixture.componentInstance.options.set([
      { value: 'entraide', labelKey: 'categories.entraide', label: 'Entraide' },
      { value: 'modding', labelKey: 'categories.modding', label: 'Modding' },
    ]);
    fixture.componentInstance.control.setValue('modding');
    fixture.detectChanges();
    const trigger = fixture.nativeElement.querySelector('[role="combobox"]') as HTMLButtonElement;
    expect(trigger.textContent).toContain('Modding');
    expect(trigger.textContent).not.toContain('categories.');
    trigger.click();
    fixture.detectChanges();
    expect(optionLabels()).toEqual(['Help', 'Modding']);
    fixture.destroy();
  });

  it('ngModel : valeur initiale numérique et mise à jour', async () => {
    const fixture = TestBed.createComponent(NgModelHostComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const trigger: HTMLButtonElement = fixture.nativeElement.querySelector('[role="combobox"]');
    expect(trigger.getAttribute('aria-label')).toBe('Size');
    expect(trigger.textContent).toContain('50');

    key(trigger, 'ArrowDown');
    fixture.detectChanges();
    key(trigger, 'ArrowUp');
    key(trigger, 'Enter');
    fixture.detectChanges();
    expect(fixture.componentInstance.size).toBe(20);
    fixture.destroy();
  });

  it('[(value)] : option de valeur null, groupes nommés', () => {
    const fixture = TestBed.createComponent(ModelHostComponent);
    fixture.detectChanges();
    const trigger: HTMLButtonElement = fixture.nativeElement.querySelector('[role="combobox"]');
    expect(trigger.textContent).toContain('None');

    trigger.click();
    fixture.detectChanges();
    const group = overlay.querySelector<HTMLElement>('[role="group"]')!;
    const groupLabel = overlay.querySelector(`[id="${group.getAttribute('aria-labelledby')}"]`);
    expect(groupLabel?.textContent?.trim()).toBe('Modes');
    expect(options()[0].getAttribute('aria-selected')).toBe('true');

    key(trigger, 'End');
    key(trigger, 'Enter');
    fixture.detectChanges();
    expect(fixture.componentInstance.mode()).toBe('b');
    fixture.destroy();
  });

  it('médias : icône et sprite décoratifs dans les options et le déclencheur', () => {
    const fixture = TestBed.createComponent(ModelHostComponent);
    fixture.componentInstance.mode.set('b');
    fixture.detectChanges();
    const trigger: HTMLButtonElement = fixture.nativeElement.querySelector('[role="combobox"]');
    const triggerSprite = trigger.querySelector('app-pvzf-sprite img');
    expect(triggerSprite?.getAttribute('src') ?? triggerSprite?.getAttribute('srcset')).toContain('assets/pvzf/book');
    expect(triggerSprite?.getAttribute('alt')).toBe('');

    trigger.click();
    fixture.detectChanges();
    const [none, alpha, beta] = options();
    expect(none.querySelector('app-icon, app-pvzf-sprite')).toBeNull();
    expect(alpha.querySelector('app-icon svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(beta.querySelector('app-pvzf-sprite img')).not.toBeNull();
    expect(beta.textContent?.trim()).toBe('Beta');
    fixture.destroy();
  });
});
