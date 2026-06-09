import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { TranslateModule } from '@ngx-translate/core';

import {
  ForumMediaUploadService,
  UploadEvent,
  UploadedImage,
} from '../../../services/request/forum/forum-media.service';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { IconComponent } from '../icon/icon.component';

/** Usage prédéfini : choisit le service d'upload sous-jacent. */
export type ImageUploadMode = 'forum' | 'tutorial';

/** Signature d'une fonction d'upload custom (prioritaire sur `mode`). */
export type UploadFn = (file: File, alt: string) => Observable<UploadEvent>;

const ALLOWED_TYPES = ['image/png', 'image/jpeg', 'image/webp', 'image/gif'] as const;
const ALLOWED_EXTENSIONS = ['.png', '.jpg', '.jpeg', '.webp', '.gif'];
const MAX_SIZE_BYTES = 8 * 1024 * 1024; // 8 Mo

/**
 * Upload d'image partagé (forum + tutoriel), signal-first / OnPush / zoneless.
 *
 * - Drag & drop OU clic pour sélectionner ; preview locale + barre de progression.
 * - Texte alternatif (alt) OBLIGATOIRE avant validation (préparation SEO #02).
 * - Validation client (type + taille) AVANT envoi ; le serveur revalide.
 * - Sélection du service via `mode` (`forum` | `tutorial`) ou via `uploadFn`
 *   injectée (prioritaire) pour une réutilisation totale.
 *
 * Émet `uploaded` ({ url, alt }) une fois l'upload réussi.
 */
@Component({
  selector: 'app-image-upload',
  standalone: true,
  imports: [TranslateModule, IconComponent],
  templateUrl: './image-upload.html',
  styleUrl: './image-upload.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImageUploadComponent {
  private readonly forumMedia = inject(ForumMediaUploadService);
  private readonly lessonService = inject(LessonService);
  private readonly destroyRef = inject(DestroyRef);

  /** Usage par défaut si aucune `uploadFn` n'est fournie. */
  readonly mode = input<ImageUploadMode>('forum');
  /** Fonction d'upload custom (prioritaire sur `mode`). */
  readonly uploadFn = input<UploadFn | null>(null);
  /** Vide la sélection après succès (utile pour insertion répétée). */
  readonly resetAfterUpload = input<boolean>(false);

  /** Émis au succès d'upload. */
  readonly uploaded = output<UploadedImage>();

  private readonly fileInput = viewChild<ElementRef<HTMLInputElement>>('fileInput');

  protected readonly file = signal<File | null>(null);
  protected readonly previewUrl = signal<string | null>(null);
  protected readonly alt = signal<string>('');
  protected readonly dragging = signal<boolean>(false);
  protected readonly uploading = signal<boolean>(false);
  protected readonly progress = signal<number>(0);
  protected readonly error = signal<string | null>(null);

  protected readonly accept = ALLOWED_TYPES.join(',');
  protected readonly maxSizeMb = MAX_SIZE_BYTES / (1024 * 1024);

  /** Upload possible : fichier valide + alt non vide + pas d'upload en cours. */
  protected readonly canUpload = computed(
    () => this.file() !== null && this.alt().trim().length > 0 && !this.uploading(),
  );

  // --- Sélection de fichier --------------------------------------------------

  protected onPickClick(): void {
    this.fileInput()?.nativeElement.click();
  }

  protected onFileInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const picked = input.files?.[0] ?? null;
    input.value = '';
    if (picked) this.setFile(picked);
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(true);
  }

  protected onDragLeave(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    const picked = event.dataTransfer?.files?.[0] ?? null;
    if (picked) this.setFile(picked);
  }

  private setFile(file: File): void {
    const validationKey = this.validate(file);
    if (validationKey) {
      this.error.set(validationKey);
      return;
    }
    this.revokePreview();
    this.error.set(null);
    this.progress.set(0);
    this.file.set(file);
    this.previewUrl.set(URL.createObjectURL(file));
  }

  /** @returns clé i18n d'erreur, ou `null` si valide. */
  private validate(file: File): string | null {
    const lowerName = file.name.toLowerCase();
    const extOk = ALLOWED_EXTENSIONS.some((ext) => lowerName.endsWith(ext));
    const typeOk = (ALLOWED_TYPES as readonly string[]).includes(file.type);
    if (!extOk || !typeOk) return 'shared.imageUpload.errorType';
    if (file.size > MAX_SIZE_BYTES) return 'shared.imageUpload.errorSize';
    return null;
  }

  protected onAltInput(event: Event): void {
    this.alt.set((event.target as HTMLInputElement).value);
  }

  protected clear(): void {
    this.revokePreview();
    this.file.set(null);
    this.previewUrl.set(null);
    this.alt.set('');
    this.progress.set(0);
    this.error.set(null);
    this.uploading.set(false);
  }

  // --- Upload ----------------------------------------------------------------

  protected submit(): void {
    if (!this.canUpload()) return;
    const file = this.file()!;
    const alt = this.alt().trim();

    this.uploading.set(true);
    this.progress.set(0);
    this.error.set(null);

    this.resolveUpload(file, alt)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (event) => {
          if (event.kind === 'progress') {
            this.progress.set(event.progress);
          } else {
            this.onSuccess(event.result, alt);
          }
        },
        error: () => {
          this.uploading.set(false);
          this.error.set('shared.imageUpload.errorUpload');
        },
      });
  }

  private onSuccess(result: UploadedImage, alt: string): void {
    this.uploading.set(false);
    this.progress.set(100);
    this.uploaded.emit({
      url: result.url,
      alt: result.alt ?? alt,
      srcset: result.srcset,
      width: result.width,
      height: result.height,
    });
    if (this.resetAfterUpload()) this.clear();
  }

  /** Sélectionne la source d'upload : `uploadFn` > `mode`. */
  private resolveUpload(file: File, alt: string): Observable<UploadEvent> {
    const custom = this.uploadFn();
    if (custom) return custom(file, alt);

    if (this.mode() === 'tutorial') {
      // Le endpoint tuto ne rapporte pas la progression : on synthétise un `done`.
      return new Observable<UploadEvent>((subscriber) => {
        const sub = this.lessonService.uploadMedia(file).subscribe({
          next: ({ url, srcset, width, height }) =>
            subscriber.next({ kind: 'done', result: { url, alt, srcset, width, height } }),
          error: (err) => subscriber.error(err),
          complete: () => subscriber.complete(),
        });
        return () => sub.unsubscribe();
      });
    }

    return this.forumMedia.uploadImageWithProgress(file, alt);
  }

  private revokePreview(): void {
    const url = this.previewUrl();
    if (url) URL.revokeObjectURL(url);
  }
}
