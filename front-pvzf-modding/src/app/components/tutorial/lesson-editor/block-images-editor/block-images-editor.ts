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
  inject,
  input,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { ReactiveFormsModule } from '@angular/forms';
import { moveItemInArray } from '@angular/cdk/drag-drop';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LessonService } from '../../../../services/request/tutorial/lesson.service';
import { ToastService } from '../../../../services/toaster/toast.service';
import { UploadedImage } from '../../../../services/request/forum/forum-media.service';
import { apiErrorMessage } from '../../../../core/api-error';
import { MediaImageComponent } from '../../../shared/media-image/media-image';
import { MediaCompareComponent } from '../../../shared/media-compare/media-compare';
import { ImageUploadComponent } from '../../../shared/image-upload/image-upload';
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
    ImageUploadComponent,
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

  /** Upload d'un fichier vers une ligne d'image ; renseigne l'url au succès. */
  protected async onImageFile(row: EditableImage, event: Event): Promise<void> {
    const file = this.takeFile(event);
    if (!file) return;
    row.uploading.set(true);
    try {
      const { url } = await firstValueFrom(this.lessonService.uploadMedia(file));
      row.url.setValue(url);
    } catch (error) {
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lessonEditor.media.uploadFailed'));
    } finally {
      row.uploading.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Succès du composant d'upload partagé pour une ligne image/gallery. */
  protected onImageUploaded(row: EditableImage, image: UploadedImage): void {
    row.url.setValue(image.url);
    if (!row.alt.value.trim() && image.alt?.trim()) {
      row.alt.setValue(image.alt.trim().slice(0, ALT_MAX));
    }
    row.variants.set({ srcset: image.srcset, width: image.width, height: image.height });
    this.cdr.markForCheck();
  }

  /** Succès du composant d'upload partagé pour un côté du bloc compare. */
  protected onCompareUploaded(side: 'before' | 'after', image: UploadedImage): void {
    const block = this.block();
    (side === 'before' ? block.beforeUrl : block.afterUrl).setValue(image.url);
    this.cdr.markForCheck();
  }

  /** Upload pour un cote (before/after) du bloc compare. */
  protected async onCompareFile(side: 'before' | 'after', event: Event): Promise<void> {
    const file = this.takeFile(event);
    if (!file) return;
    const block = this.block();
    const flag = side === 'before' ? block.beforeUploading : block.afterUploading;
    const control = side === 'before' ? block.beforeUrl : block.afterUrl;
    flag.set(true);
    try {
      const { url } = await firstValueFrom(this.lessonService.uploadMedia(file));
      control.setValue(url);
    } catch (error) {
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lessonEditor.media.uploadFailed'));
    } finally {
      flag.set(false);
      this.cdr.markForCheck();
    }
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
