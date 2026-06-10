import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  EventEmitter,
  Input,
  Output,
  signal,
  viewChild,
} from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

/**
 * Modale de modération réutilisable (standalone, OnPush, signal-first).
 *
 * Deux modes :
 *  - `requireReason = true` (hide/freeze) : affiche un textarea « motif » OBLIGATOIRE ;
 *    le bouton de confirmation reste désactivé tant que le motif est vide.
 *  - `requireReason = false` (unhide/unfreeze) : simple confirmation sans motif.
 *
 * Le parent contrôle la visibilité via `[open]`. Émet `confirm(reason)` (chaîne vide
 * si pas de motif) ou `cancel`. Accessible : role=dialog, focus trap léger, ESC.
 */
@Component({
  selector: 'app-moderation-modal',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './moderation-modal.html',
  styleUrl: './moderation-modal.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModerationModalComponent {
  /** Titre de la modale (clé i18n déjà traduite par le parent ou libellé brut). */
  @Input({ required: true }) title = '';
  /** Message explicatif optionnel. */
  @Input() message: string | null = null;
  /** Affiche le champ motif obligatoire (actions hide/freeze). */
  @Input() requireReason = false;
  /** Affiche un champ « note » facultatif (actions resolve/reject) ; n'empêche pas la confirmation. */
  @Input() optionalNote = false;
  /** Libellé du champ (clé i18n déjà traduite par le parent). Défaut : libellés de motif. */
  @Input() fieldLabel: string | null = null;
  /** Placeholder du champ (clé i18n déjà traduite par le parent). */
  @Input() fieldPlaceholder: string | null = null;
  /** Libellé du bouton de confirmation (déjà traduit). */
  @Input() confirmLabel: string | null = null;
  /** Variante visuelle du bouton de confirmation. */
  @Input() danger = false;
  /** Requête en vol : verrouille les boutons. */
  @Input() pending = false;

  private readonly _open = signal(false);
  @Input()
  set open(value: boolean) {
    this._open.set(value);
    if (value) {
      this.reason.set('');
    }
  }
  protected readonly isOpen = this._open;

  @Output() readonly confirm = new EventEmitter<string>();
  @Output() readonly dismissed = new EventEmitter<void>();

  protected readonly reason = signal('');

  private readonly dialogRef = viewChild<ElementRef<HTMLElement>>('dialog');

  protected onReasonInput(event: Event): void {
    this.reason.set((event.target as HTMLTextAreaElement).value);
  }

  protected canConfirm(): boolean {
    if (this.pending) return false;
    return !this.requireReason || this.reason().trim().length > 0;
  }

  protected onConfirm(): void {
    if (!this.canConfirm()) return;
    this.confirm.emit(this.reason().trim());
  }

  protected onCancel(): void {
    if (this.pending) return;
    this.dismissed.emit();
  }

  protected onBackdrop(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.onCancel();
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.stopPropagation();
      this.onCancel();
    }
  }
}
