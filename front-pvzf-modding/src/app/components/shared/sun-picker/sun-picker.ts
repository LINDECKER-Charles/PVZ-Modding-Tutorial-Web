import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

import { PvzfSpriteComponent } from '../pvzf-sprite/pvzf-sprite';

/**
 * Sélecteur de difficulté à soleils cliquables (radiogroup accessible).
 * Liaison bidirectionnelle `value` ; navigable au clavier (flèches/Home/End).
 * Réutilise le champ `difficulty` existant (1..max).
 */
@Component({
  selector: 'app-sun-picker',
  standalone: true,
  imports: [TranslateModule, PvzfSpriteComponent],
  templateUrl: './sun-picker.html',
  styleUrl: './sun-picker.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SunPickerComponent {
  /** Difficulté sélectionnée (1..max), liaison bidirectionnelle. */
  readonly value = model<number>(1);
  readonly max = input<number>(3);
  readonly disabled = input<boolean>(false);

  protected readonly scale = computed(() =>
    Array.from({ length: Math.max(1, this.max()) }, (_, i) => i + 1),
  );

  /** Une difficulté n'est affichée que dans la plage valide (1..max) ; 0 = non renseigné. */
  protected readonly hasSelection = computed(() => this.value() >= 1 && this.value() <= this.max());

  protected select(n: number): void {
    if (this.disabled()) return;
    this.value.set(n);
  }

  /** Roving keyboard : flèches incrémentent/décrémentent, Home/End vont aux bornes. */
  protected onKey(event: KeyboardEvent): void {
    if (this.disabled()) return;
    const max = this.max();
    let next: number;
    switch (event.key) {
      case 'ArrowRight':
      case 'ArrowUp':
        next = Math.min(max, this.value() + 1);
        break;
      case 'ArrowLeft':
      case 'ArrowDown':
        next = Math.max(1, this.value() - 1);
        break;
      case 'Home':
        next = 1;
        break;
      case 'End':
        next = max;
        break;
      default:
        return;
    }
    event.preventDefault();
    this.value.set(next);
  }

  protected levelKey(n: number): string {
    return `shared.ui.sunPicker.level${n}`;
  }
}
