import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * Séparateur décoratif PvZ : deux pointillés bois encadrant un yin-yang rotatif.
 * Purement présentationnel (`role=separator`, contenu `aria-hidden`).
 */
@Component({
  selector: 'app-fusion-sep',
  standalone: true,
  template: `<span class="yin" aria-hidden="true">☯</span>`,
  styleUrl: './fusion-sep.css',
  host: {
    class: 'fusion-sep',
    role: 'separator',
    'aria-orientation': 'horizontal',
  },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FusionSepComponent {}
