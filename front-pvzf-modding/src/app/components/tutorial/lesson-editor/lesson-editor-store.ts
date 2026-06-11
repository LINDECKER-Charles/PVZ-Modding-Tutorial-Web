/**
 * Etat local du canvas de l'éditeur de leçon : liste ordonnée de blocs
 * éditables, repli par bloc et annonces a11y (aria-live).
 *
 * Service NON root : fourni par LessonEditorComponent (une instance par
 * éditeur). Les projections/validations délèguent au mapper pur.
 */
import { Injectable, computed, inject, signal } from '@angular/core';
import { moveItemInArray } from '@angular/cdk/drag-drop';
import { TranslateService } from '@ngx-translate/core';

import { ContentBlock, ContentBlockInput } from '../../../models/tutorial/tutorial.model';
import {
  EditableBlock,
  blocksValid,
  markBlockTouched,
  toContentBlock,
  toInput,
} from './lesson-block-mapper';

@Injectable()
export class LessonEditorStore {
  private readonly translate = inject(TranslateService);

  readonly blocks = signal<EditableBlock[]>([]);

  /** uids des blocs repliés (#13) : corps masqué, en-tête seul. */
  readonly collapsedBlocks = signal<ReadonlySet<number>>(new Set<number>());

  /** Annonce a11y pour les déplacements/suppressions de blocs (aria-live). */
  readonly liveAnnounce = signal<string>('');

  readonly hasBlocks = computed(() => this.blocks().length > 0);

  /** Aperçu live : projection des blocs éditables vers des ContentBlock rendus. */
  readonly previewBlocks = computed<ContentBlock[]>(() =>
    this.blocks().map((b, index) => toContentBlock(b, index)),
  );

  setBlocks(blocks: EditableBlock[]): void {
    this.blocks.set(blocks);
  }

  append(block: EditableBlock): void {
    this.blocks.update((list) => [...list, block]);
  }

  insertAt(block: EditableBlock, index: number): void {
    this.blocks.update((list) => {
      const next = [...list];
      next.splice(Math.max(0, Math.min(index, next.length)), 0, block);
      return next;
    });
  }

  removeBlock(uid: number): void {
    this.blocks.update((list) => list.filter((b) => b.uid !== uid));
    this.collapsedBlocks.update((set) => {
      if (!set.has(uid)) return set;
      const next = new Set(set);
      next.delete(uid);
      return next;
    });
    this.announce('tutorial.lessonEditor.blockDeleted');
  }

  /** Réordonnancement interne (DnD canvas) avec annonce de la position cible. */
  reorder(from: number, to: number): void {
    const reordered = [...this.blocks()];
    moveItemInArray(reordered, from, to);
    this.blocks.set(reordered);
    this.announcePosition(to);
  }

  moveUp(index: number): void {
    if (index <= 0) return;
    this.reorder(index, index - 1);
  }

  moveDown(index: number): void {
    if (index >= this.blocks().length - 1) return;
    this.reorder(index, index + 1);
  }

  // --- Repli des blocs (#13) -------------------------------------------------

  isCollapsed(uid: number): boolean {
    return this.collapsedBlocks().has(uid);
  }

  toggleCollapse(uid: number): void {
    this.collapsedBlocks.update((set) => {
      const next = new Set(set);
      if (next.has(uid)) next.delete(uid);
      else next.add(uid);
      return next;
    });
  }

  // --- Validation / soumission ------------------------------------------------

  blocksValid(): boolean {
    return blocksValid(this.blocks());
  }

  markAllTouched(): void {
    this.blocks().forEach(markBlockTouched);
  }

  toInputs(): ContentBlockInput[] {
    return this.blocks().map((b, i) => toInput(b, i));
  }

  // --- Annonces a11y ------------------------------------------------------------

  private announcePosition(index: number): void {
    this.liveAnnounce.set(
      this.translate.instant('tutorial.lessonEditor.blockMoved', { position: index + 1 }),
    );
  }

  private announce(key: string): void {
    this.liveAnnounce.set(this.translate.instant(key));
  }
}
