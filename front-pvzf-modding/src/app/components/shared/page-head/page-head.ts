import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { PvzfSpriteComponent } from '../pvzf-sprite/pvzf-sprite';

/**
 * En-tête « hero » partagé (bandeau ciel + soleil décoratif).
 * Remplace les `<h1>` plats : kicker, titre, accroche et slot d'actions.
 *
 * Tous les textes sont passés déjà résolus par l'appelant (qui applique `| translate`)
 * pour rester agnostique du namespace i18n de chaque page.
 * Le slot d'actions se projette via `<… actions>` (aligné à droite, bas).
 */
@Component({
  selector: 'app-page-head',
  standalone: true,
  imports: [PvzfSpriteComponent],
  templateUrl: './page-head.html',
  styleUrl: './page-head.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PageHeadComponent {
  /** Kicker court au-dessus du titre (ex. « 🪧 Community »). */
  readonly kicker = input<string | null>(null);
  /** Titre principal (h1). */
  readonly heading = input.required<string>();
  /** Accroche optionnelle sous le titre. */
  readonly lead = input<string | null>(null);
}
