import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  EventEmitter,
  Input,
  Output,
  PLATFORM_ID,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { TranslateModule } from '@ngx-translate/core';

/**
 * Modale de moderation reutilisable (standalone, OnPush, signal-first).
 *
 * Deux modes :
 *  - requireReason = true (hide/freeze) : affiche un textarea motif OBLIGATOIRE ;
 *    le bouton de confirmation reste desactive tant que le motif est vide.
 *  - requireReason = false (unhide/unfreeze) : simple confirmation sans motif.
 *
 * Le parent controle la visibilite via [open]. Emet confirm(reason) (chaine vide
 * si pas de motif) ou dismissed.
 * Accessible : role=dialog, aria-modal, focus trap (Tab/Shift+Tab), ESC, focus
 * initial sur le dialog, restauration du focus declencheur a la fermeture.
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
  /** Titre de la modale (cle i18n deja traduite par le parent ou libelle brut). */
  @Input({ required: true }) title = '';
  /** Message explicatif optionnel. */
  @Input() message: string | null = null;
  /** Affiche le champ motif obligatoire (actions hide/freeze). */
  @Input() requireReason = false;
  /** Affiche un champ note facultatif (actions resolve/reject) ; n'empeche pas la confirmation. */
  @Input() optionalNote = false;
  /** Libelle du champ (cle i18n deja traduite par le parent). */
  @Input() fieldLabel: string | null = null;
  /** Placeholder du champ (cle i18n deja traduite par le parent). */
  @Input() fieldPlaceholder: string | null = null;
  /** Libelle du bouton de confirmation (deja traduit). */
  @Input() confirmLabel: string | null = null;
  /** Variante visuelle du bouton de confirmation. */
  @Input() danger = false;
  /** Requete en vol : verrouille les boutons. */
  @Input() pending = false;

  private readonly platformId = inject(PLATFORM_ID);

  /** Element qui avait le focus avant l'ouverture ; restaure a la fermeture. */
  private triggerEl: HTMLElement | null = null;

  private readonly _open = signal(false);
  @Input()
  set open(value: boolean) {
    const wasOpen = this._open();
    this._open.set(value);
    if (value) {
      this.reason.set('');
      if (isPlatformBrowser(this.platformId)) {
        this.triggerEl = document.activeElement as HTMLElement | null;
      }
      // Focus initial sur le dialog une fois rendu.
      queueMicrotask(() => this.dialogRef()?.nativeElement.focus());
    } else if (wasOpen) {
      // Restauration du focus au declencheur a la fermeture.
      if (isPlatformBrowser(this.platformId)) {
        this.triggerEl?.focus?.();
        this.triggerEl = null;
      }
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

  /** Gere Escape et le focus trap (Tab/Shift+Tab) dans le dialog. */
  protected onDialogKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.stopPropagation();
      this.onCancel();
      return;
    }
    if (event.key === 'Tab') {
      this.trapFocus(event);
    }
  }

  /** Piege le focus a l interieur du dialog (Tab / Shift+Tab cyclique). */
  private trapFocus(event: KeyboardEvent): void {
    const root = this.dialogRef()?.nativeElement;
    if (!root) return;
    const focusables = root.querySelectorAll<HTMLElement>(
      'a[href], button:not([disabled]), input:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
    );
    if (focusables.length === 0) return;
    const first = focusables[0];
    const last = focusables[focusables.length - 1];
    const active = root.ownerDocument.activeElement as HTMLElement | null;
    if (event.shiftKey && active === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && active === last) {
      event.preventDefault();
      first.focus();
    }
  }
}
