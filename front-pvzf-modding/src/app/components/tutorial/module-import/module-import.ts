import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { ModuleTransferService } from '../../../services/request/tutorial/module-transfer.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { FormState } from '../../../services/forms/form-state';
import { NATIVE_NAMES } from '../../../models/i18n/i18n.model';
import {
  ImportMode,
  ImportPreview,
  ImportReport,
} from '../../../models/tutorial/tutorial.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

const ACCEPT = '.zip,.json';

/**
 * Écran d'import d'un module (MODDER+). Flow : sélection fichier -> prévisualisation
 * (schéma/compatibilité/modules/médias) -> choix du mode -> import -> rapport.
 *
 * Signal-first + OnPush. `FormState` fourni au niveau composant (instance isolée).
 * L'accès MODDER est garanti par le guard de route ; un repli `isModdeurSignal()`
 * masque l'écran si la garde était contournée.
 */
@Component({
  selector: 'app-tutorial-module-import',
  standalone: true,
  imports: [TranslateModule, RouterLink, LocLinkPipe],
  templateUrl: './module-import.html',
  styleUrl: './module-import.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class ModuleImportComponent {
  private readonly transferService = inject(ModuleTransferService);
  protected readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly previewState = inject(FormState);
  protected readonly importState = new FormState();

  protected readonly accept = ACCEPT;

  /** Fichier sélectionné en attente d'inspection/import. */
  protected readonly file = signal<File | null>(null);
  /** Résumé renvoyé par la prévisualisation. */
  protected readonly preview = signal<ImportPreview | null>(null);
  /** Rapport renvoyé après l'import. */
  protected readonly report = signal<ImportReport | null>(null);
  /** Survol actif de la zone de dépôt. */
  protected readonly dragging = signal<boolean>(false);
  /** Mode d'import sélectionné (défaut : mise à jour par slug). */
  protected readonly mode = signal<ImportMode>('upsert');

  protected readonly isModdeur = computed(() => this.auth.isModdeurSignal());

  /** Import autorisé : un aperçu compatible et aucun import en cours. */
  protected readonly canImport = computed(
    () => this.preview()?.compatible === true && !this.importState.loading(),
  );

  protected nativeName(code: string): string {
    return NATIVE_NAMES[code] ?? code;
  }

  protected onFileInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectFile(input.files?.[0] ?? null);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    this.selectFile(event.dataTransfer?.files?.[0] ?? null);
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(true);
  }

  protected onDragLeave(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
  }

  /** Pose le fichier, réinitialise aperçu/rapport, puis lance la prévisualisation. */
  private selectFile(file: File | null): void {
    if (!file) return;
    this.file.set(file);
    this.preview.set(null);
    this.report.set(null);
    this.importState.reset();
    this.runPreview(file);
  }

  private runPreview(file: File): void {
    this.previewState
      .run(this.transferService.importPreview(file), {
        onSuccess: (result) => this.preview.set(result),
        mapError: (err) => this.errorMessage(err),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ error: () => undefined });
  }

  protected confirmImport(): void {
    const file = this.file();
    if (!file || !this.canImport()) return;

    this.importState
      .run(this.transferService.importModule(file, this.mode()), {
        onSuccess: (report) => {
          this.report.set(report);
          this.toaster.success(this.translate.instant('tutorial.transfer.importSuccess'));
        },
        mapError: (err) => this.errorMessage(err),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ error: () => undefined });
  }

  protected reset(): void {
    this.file.set(null);
    this.preview.set(null);
    this.report.set(null);
    this.previewState.reset();
    this.importState.reset();
  }

  private errorMessage(err: unknown): string {
    const message = (err as { error?: { message?: string } })?.error?.message;
    return message ?? this.translate.instant('tutorial.transfer.errorGeneric');
  }
}
