import { Component, provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { OverlayContainer } from '@angular/cdk/overlay';
import { TranslateModule } from '@ngx-translate/core';

import { SelectComponent } from './select.component';
import { SelectItem } from './select.model';

/**
 * Garde-fou zoneless : l'application tourne sans zone.js (la cible de test, elle,
 * est zonée). Entrées passées par binding d'un hôte, rafraîchissement par
 * signaux uniquement (aucun detectChanges manuel).
 */
@Component({
  standalone: true,
  imports: [SelectComponent, ReactiveFormsModule],
  template: `
    <app-select
      ariaLabel="Language"
      [searchable]="searchable()"
      [options]="options()"
      [formControl]="control"
    />
  `,
})
class ZonelessHostComponent {
  public readonly searchable = signal(true);
  public readonly options = signal<SelectItem<string>[]>([
    { value: 'en', label: 'English', lang: 'en', keywords: 'anglais' },
    { value: 'fr', label: 'Français', lang: 'fr', keywords: 'french' },
    { value: 'ja', label: '日本語', lang: 'ja', keywords: 'japanese' },
  ]);
  public readonly control = new FormControl<string | null>('en');
}

describe('SelectComponent (zoneless)', () => {
  let fixture: ComponentFixture<ZonelessHostComponent>;
  let overlay: HTMLElement;
  let trigger: HTMLButtonElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ZonelessHostComponent, TranslateModule.forRoot()],
      providers: [provideZonelessChangeDetection()],
    }).compileComponents();
    overlay = TestBed.inject(OverlayContainer).getContainerElement();
    fixture = TestBed.createComponent(ZonelessHostComponent);
    await fixture.whenStable();
    trigger = fixture.nativeElement.querySelector('[role="combobox"]');
  });

  afterEach(() => fixture.destroy());

  it('ouvre, filtre par mot-clé et valide sans zone.js', async () => {
    expect(trigger.textContent).toContain('English');

    trigger.click();
    await fixture.whenStable();
    const filter = overlay.querySelector<HTMLInputElement>('input[role="combobox"]')!;
    expect(trigger.getAttribute('aria-expanded')).toBe('true');
    expect(document.activeElement).toBe(filter);

    filter.value = 'japan';
    filter.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    const options = overlay.querySelectorAll<HTMLElement>('[role="option"]');
    expect(options.length).toBe(1);
    expect(options[0].getAttribute('lang')).toBeNull();
    expect(options[0].querySelector('[lang="ja"]')).not.toBeNull();

    filter.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    await fixture.whenStable();
    expect(fixture.componentInstance.control.value).toBe('ja');
    expect(trigger.getAttribute('aria-expanded')).toBe('false');
    expect(trigger.textContent).toContain('日本語');
    expect(document.activeElement).toBe(trigger);
  });

  it('reflète une valeur écrite par le formulaire', async () => {
    fixture.componentInstance.control.setValue('fr');
    await fixture.whenStable();
    expect(trigger.textContent).toContain('Français');
  });
});
