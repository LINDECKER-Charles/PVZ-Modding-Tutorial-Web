import { ChangeDetectionStrategy, Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { RevealDirective } from '../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

/**
 * Coquille commune des écrans d'action auth/profil :
 * `action-shell` → (lien retour) → `action-hero` (eyebrow/title/lead) →
 * `action-card` avec blocs d'alerte error/success → `<ng-content>` (corps du
 * formulaire projeté).
 *
 * Signal-first / OnPush : error & success sont passés en `string | null`
 * (typiquement `state.error()` / `state.success()` d'un {@link FormState}).
 *
 * Les libellés sont des clés i18n résolues via le pipe `translate`. Pour passer
 * un texte déjà traduit (ex. message serveur), utiliser les inputs `*Text`.
 */
@Component({
  selector: 'app-form-action',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, TranslateModule, LocLinkPipe],
  templateUrl: './form-action.component.html',
  styleUrl: './form-action.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FormActionComponent {
  /** RouterLink du lien retour (passé à `locLink`). Si absent, pas de lien retour. */
  @Input() backLink: string | null = null;
  /** Clé i18n du libellé du lien retour. */
  @Input() backLabelKey: string | null = null;

  /** Clé i18n de l'eyebrow. */
  @Input() eyebrowKey: string | null = null;
  /** Clé i18n du titre. */
  @Input() titleKey: string | null = null;
  /** Clé i18n du lead. */
  @Input() leadKey: string | null = null;
  /** `id` du titre pour `aria-labelledby` sur la carte. */
  @Input() titleId: string | null = null;

  /** Message d'erreur déjà traduit (signal-first : `string | null`). */
  @Input() error: string | null = null;
  /** Message de succès déjà traduit (signal-first : `string | null`). */
  @Input() success: string | null = null;

  /** Variante danger (hero + carte), ex. suppression de compte. */
  @Input() danger = false;
}
