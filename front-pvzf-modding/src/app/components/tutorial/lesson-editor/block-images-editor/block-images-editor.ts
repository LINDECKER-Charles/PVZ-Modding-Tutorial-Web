/**
 * Edition des médias d'un bloc de leçon : lignes d'images (blocs `image` et
 * `gallery`, réordonnancement + upload) et côtés avant/après (bloc `compare`).
 *
 * Mutations directes sur l'EditableBlock reçu en input (FormControl/signaux
 * partagés avec l'éditeur parent) : aucune synchronisation à émettre, l'état
 * reste la source unique du canvas.
 */
import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  inject,
  input,
  WritableSignal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { ReactiveFormsModule } from '@angular/forms';
import { moveItemInArray } from '@angular/cdk/drag-drop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LessonService, MediaUploadEvent } from '../../../../services/request/tutorial/lesson.service';
import { ToastService } from '../../../../services/toaster/toast.service';
import { apiErrorMessage } from '../../../../core/api-error';
import { MediaImageComponent } from '../../../shared/media-image/media-image';
import { MediaCompareComponent } from '../../../shared/media-compare/media-compare';
import { CompareMedia, MediaImage } from '../../../../models/tutorial/tutorial.model';
import {
  ALT_MAX,
  CAPTION_MAX,
  EditableBlock,
  EditableImage,
  GALLERY_MAX,
  LABEL_MAX,
  comparePreview,
  imagePreview,
  makeImageRow,
} from '../lesson-block-mapper';

@Component({
  selector: 'app-block-images-editor',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    NgTemplateOutlet,
    TranslateModule,
    MediaImageComponent,
    MediaCompareComponent,
  ],
  templateUrl: './block-images-editor.html',
  styleUrl: './block-images-editor.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlockImagesEditorComponent {
  private readonly lessonService = inject(LessonService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly destroyRef = inject(DestroyRef);

  /** Bloc édité (type image, gallery ou compare). */
  readonly block = input.required<EditableBlock>();

  protected readonly GALLERY_MAX = GALLERY_MAX;
  protected readonly CAPTION_MAX = CAPTION_MAX;
  protected readonly ALT_MAX = ALT_MAX;
  protected readonly LABEL_MAX = LABEL_MAX;

  // --- Lignes d'image (image / gallery) ---------------------------------------

  protected trackImage(_index: number, row: EditableImage): number {
    return row.uid;
  }

  protected addImageRow(): void {
    const block = this.block();
    if (block.images().length >= GALLERY_MAX) return;
    block.images.update((rows) => [...rows, makeImageRow()]);
  }

  protected removeImageRow(uid: number): void {
    this.block().images.update((rows) =>
      rows.length <= 1 ? rows : rows.filter((r) => r.uid !== uid),
    );
  }

  protected moveImageUp(index: number): void {
    if (index <= 0) return;
    this.block().images.update((rows) => {
      const next = [...rows];
      moveItemInArray(next, index, index - 1);
      return next;
    });
  }

  protected moveImageDown(index: number): void {
    if (index >= this.block().images().length - 1) return;
    this.block().images.update((rows) => {
      const next = [...rows];
      moveItemInArray(next, index, index + 1);
      return next;
    });
  }

  protected canAddImage(): boolean {
    return this.block().images().length < GALLERY_MAX;
  }

  // --- Upload -------------------------------------------------------------------

  /** Upload d'un fichier vers une ligne d'image ; renseigne url + variantes au succès. */
  protected onImageFile(row: EditableImage, event: Event): void {
    const file = this.takeFile(event);
    if (!file) return;
    row.uploading.set(true);
    row.progress.set(0);
    this.uploadWithProgress(
      file,
      row.progress,
      row.uploading,
      ({ url, srcset, width, height }) => {
        row.url.setValue(url);
        row.variants.set({ srcset, width, height });
      },
    );
  }

  /** Upload pour un cote (before/after) du bloc compare. */
  protected onCompareFile(side: 'before' | 'after', event: Event): void {
    const file = this.takeFile(event);
    if (!file) return;
    const block = this.block();
    const uploading = side === 'before' ? block.beforeUploading : block.afterUploading;
    const progress = side === 'before' ? block.beforeProgress : block.afterProgress;
    const control = side === 'before' ? block.beforeUrl : block.afterUrl;
    uploading.set(true);
    progress.set(0);
    this.uploadWithProgress(file, progress, uploading, ({ url }) => control.setValue(url));
  }

  /**
   * Pilote l'upload média avec progression : alimente `progress` (0..100), bascule
   * `uploading` à false en fin de flux, applique `onDone` au succès, toaste à l'erreur.
   */
  private uploadWithProgress(
    file: File,
    progress: WritableSignal<number>,
    uploading: WritableSignal<boolean>,
    onDone: (result: { url: string; srcset?: string; width?: number; height?: number }) => void,
  ): void {
    this.lessonService
      .uploadMediaWithProgress(file)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (event: MediaUploadEvent) => {
          if (event.kind === 'progress') {
            progress.set(event.progress);
          } else {
            onDone(event.result);
          }
          this.cdr.markForCheck();
        },
        error: (error) => {
          uploading.set(false);
          this.toaster.error(
            apiErrorMessage(error) ?? this.translate.instant('tutorial.lessonEditor.media.uploadFailed'),
          );
          this.cdr.markForCheck();
        },
        complete: () => {
          uploading.set(false);
          this.cdr.markForCheck();
        },
      });
  }

  /** Recupere le fichier choisi puis vide l'input (re-selection du meme fichier possible). */
  private takeFile(event: Event): File | null {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    input.value = '';
    return file;
  }

  // --- Aperçus -------------------------------------------------------------------

  /** Apercu live d'une seule image (bloc image). */
  protected imagePreview(row: EditableImage): MediaImage {
    return imagePreview(row);
  }

  /** Apercu live du bloc compare (null si une url manque). */
  protected comparePreview(): CompareMedia | null {
    return comparePreview(this.block());
  }
}
