import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  FormBuilder,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { CdkDragDrop, DragDropModule } from '@angular/cdk/drag-drop';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownEditorComponent } from '../../shared/markdown-editor/markdown-editor';
import { BlockRendererComponent } from '../../shared/block-renderer/block-renderer';
import { LessonVersionHistoryComponent } from '../lesson-version-history/lesson-version-history';
import { VideoEmbedComponent } from '../../shared/video-embed/video-embed';
import {
  ContentBlock,
  ContentBlockType,
  CreateLessonRequest,
  LessonDetail,
  UpdateLessonRequest,
} from '../../../models/tutorial/tutorial.model';
import { CalloutComponent } from '../../shared/callout/callout';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { PageHeadComponent } from '../../shared/page-head/page-head';
import { SunPickerComponent } from '../../shared/sun-picker/sun-picker';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { LanguageService } from '../../../services/core/language';
import { apiErrorMessage } from '../../../core/api-error';
import { getCalloutVariant } from '../../../models/tutorial/callout-catalog';
import { BlockPaletteComponent, PaletteItem } from './block-palette/block-palette';
import { BlockImagesEditorComponent } from './block-images-editor/block-images-editor';
import { LessonEditorStore } from './lesson-editor-store';
import {
  CODE_MAX,
  EditableBlock,
  HEADING_MAX,
  MARKDOWN_MAX,
  SUMMARY_MAX,
  TITLE_MAX,
  TITLE_MIN,
  VIDEO_TITLE_MAX,
  blockHasError,
  calloutSeed,
  fromContentBlock,
  fromDifficultyControl,
  makeBlock,
  toContentBlock,
  toDifficultyControl,
} from './lesson-block-mapper';

interface LanguageOption {
  value: string;
  label: string;
}

/**
 * Editeur de mini-leçon : orchestration du studio (métadonnées + palette +
 * canvas de blocs + aperçu + soumission).
 *
 * - L'état du canvas (blocs, repli, annonces a11y) vit dans LessonEditorStore
 *   (instance locale, fournie ici).
 * - Le mapping blocs éditables <-> ContentBlock est délégué au module pur
 *   `lesson-block-mapper`.
 * - La palette (BlockPaletteComponent) et l'édition des médias d'un bloc
 *   (BlockImagesEditorComponent) sont des sous-composants dédiés.
 */
@Component({
  selector: 'app-tutorial-lesson-editor',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    DragDropModule,
    MarkdownEditorComponent,
    BlockRendererComponent,
    LessonVersionHistoryComponent,
    VideoEmbedComponent,
    CalloutComponent,
    CheckboxComponent,
    PageHeadComponent,
    SunPickerComponent,
    EmptyStateComponent,
    PvzfSpriteComponent,
    BlockPaletteComponent,
    BlockImagesEditorComponent,
    TranslateModule, LocLinkPipe],
  templateUrl: './lesson-editor.html',
  styleUrl: './lesson-editor.css',
  providers: [LessonEditorStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LessonEditorComponent implements OnInit {

  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);
  private readonly lessonService = inject(LessonService);
  protected readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  /** Etat du canvas (blocs/repli/annonces) : instance locale à cet éditeur. */
  protected readonly store = inject(LessonEditorStore);

  public readonly TITLE_MIN = TITLE_MIN;
  public readonly TITLE_MAX = TITLE_MAX;
  public readonly SUMMARY_MAX = SUMMARY_MAX;
  public readonly MARKDOWN_MAX = MARKDOWN_MAX;
  public readonly CODE_MAX = CODE_MAX;
  public readonly VIDEO_TITLE_MAX = VIDEO_TITLE_MAX;
  public readonly HEADING_MAX = HEADING_MAX;

  /** Palette (drawer refermé après un drop réussi sur le canvas). */
  private readonly palette = viewChild(BlockPaletteComponent);

  /** Même liste de langages que les snippets du forum. */
  public readonly languages: readonly LanguageOption[] = [
    { value: 'csharp', label: 'C#' },
    { value: 'cpp', label: 'C++' },
    { value: 'lua', label: 'Lua' },
    { value: 'python', label: 'Python' },
    { value: 'js', label: 'JavaScript' },
    { value: 'ts', label: 'TypeScript' },
    { value: 'json', label: 'JSON' },
    { value: 'xml', label: 'XML' },
    { value: 'glsl', label: 'GLSL' },
    { value: 'hlsl', label: 'HLSL' },
    { value: 'bash', label: 'Bash' },
    { value: 'plaintext', label: 'Plain text' },
  ];

  protected readonly loading = signal<boolean>(false);
  protected readonly submitting = signal<boolean>(false);
  protected readonly isEdit = signal<boolean>(false);
  protected readonly showPreview = signal<boolean>(false);

  private editId: number | null = null;
  private moduleId: number | null = null;
  /** Slug en édition (lien « Live preview » vers la leçon réelle). */
  protected editSlug: string | null = null;

  /** Id de la leçon en édition, exposé au template (historique de versions). */
  protected readonly lessonId = signal<number | null>(null);

  protected readonly form: FormGroup = this.fb.group({
    title: this.fb.control('', {
      nonNullable: true,
      validators: [Validators.required, Validators.minLength(TITLE_MIN), Validators.maxLength(TITLE_MAX)],
    }),
    summary: this.fb.control('', { nonNullable: true, validators: [Validators.maxLength(SUMMARY_MAX)] }),
    publish: this.fb.control(false, { nonNullable: true }),
    status: this.fb.control<'draft' | 'published' | 'archived'>('draft', { nonNullable: true }),
    // '' = aucune difficulté ; sinon '1' | '2' | '3' (string côté <select>).
    difficulty: this.fb.control<'' | '1' | '2' | '3'>('', { nonNullable: true }),
  });

  protected readonly statuses = [
    { value: 'draft' as const, labelKey: 'tutorial.lessonEditor.statusDraft' },
    { value: 'published' as const, labelKey: 'tutorial.lessonEditor.statusPublished' },
    { value: 'archived' as const, labelKey: 'tutorial.lessonEditor.statusArchived' },
  ];

  /** Valeur live du titre (réagit aux frappes) pour le hero « Editing: … ». */
  protected readonly liveTitle = signal<string>('');

  /** Statut courant (signal) pour le badge permanent + la barre segmentée. */
  protected readonly currentStatus = signal<'draft' | 'published' | 'archived'>('draft');

  /**
   * En-tête hero : « Editing: {titre} » en édition (ou si un titre est saisi),
   * sinon le libellé « New mini-course ». Résolu i18n côté template via la clé.
   */
  protected readonly heroTitleKey = computed<string>(() =>
    this.liveTitle().trim() ? 'tutorial.lessonEditor.heroEditing' : 'tutorial.lessonEditor.heroNew',
  );

  /** Vrai si la leçon est publiée (badge plein vs pointillé). */
  protected readonly isPublished = computed(() => this.currentStatus() === 'published');

  /** Erreur de saisie d'un bloc (délégué au mapper pur). */
  protected readonly blockHasError = blockHasError;

  public get titleCtrl(): FormControl<string> {
    return this.form.get('title') as FormControl<string>;
  }

  /**
   * Pont SunPicker (1..max) ↔ contrôle `difficulty` (''|'1'|'2'|'3').
   * Signal (et non computed) car un FormControl n'est pas réactif : alimenté par
   * `valueChanges` + les setters. 0 = aucune difficulté (exposée via `clearDifficulty`).
   */
  protected readonly difficultyValue = signal<number>(0);

  protected get difficultyCtrl(): FormControl<'' | '1' | '2' | '3'> {
    return this.form.get('difficulty') as FormControl<'' | '1' | '2' | '3'>;
  }

  /** Sélection d'une difficulté via les soleils (1..3). */
  protected onDifficultyPick(value: number): void {
    const clamped = Math.max(1, Math.min(3, Math.round(value)));
    this.difficultyCtrl.setValue(String(clamped) as '1' | '2' | '3');
  }

  /** Remise à « aucune difficulté » (le SunPicker ne peut pas l'exprimer seul). */
  protected clearDifficulty(): void {
    this.difficultyCtrl.setValue('');
  }

  /** Bascule le statut depuis la barre segmentée (édition uniquement). */
  protected setStatus(status: 'draft' | 'published'): void {
    if (!this.isEdit()) return;
    this.form.get('status')!.setValue(status);
    this.currentStatus.set(status);
  }

  async ngOnInit(): Promise<void> {
    // Synchronise le hero (titre live), le badge de statut et la difficulté avec le formulaire.
    this.liveTitle.set(this.titleCtrl.value);
    this.titleCtrl.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((value) => this.liveTitle.set(value ?? ''));

    const statusCtrl = this.form.get('status')!;
    this.currentStatus.set(statusCtrl.value);
    statusCtrl.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((value) => this.currentStatus.set(value));

    this.difficultyValue.set(this.difficultyCtrl.value ? Number(this.difficultyCtrl.value) : 0);
    this.difficultyCtrl.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((value) => this.difficultyValue.set(value ? Number(value) : 0));

    const slug = this.route.snapshot.paramMap.get('slug');
    const moduleIdParam = this.route.snapshot.paramMap.get('moduleId');

    if (slug) {
      this.isEdit.set(true);
      this.editSlug = slug;
      await this.loadLesson(slug);
      return;
    }

    this.moduleId = moduleIdParam ? Number(moduleIdParam) : null;
    if (this.moduleId == null || Number.isNaN(this.moduleId)) {
      this.toaster.error(this.translate.instant('tutorial.lessonEditor.errorNoModule'));
      await this.router.navigate(['/', this.language.current(), 'tutorial']);
      return;
    }
    // Nouvelle leçon : démarre avec un bloc Markdown vide. La leçon hérite de la
    // langue du module (plus de champ langue côté leçon : 1 module = 1 langue).
    this.store.setBlocks([makeBlock('markdown')]);
  }

  private async loadLesson(slug: string): Promise<void> {
    this.loading.set(true);
    try {
      const lesson = await firstValueFrom(this.lessonService.getBySlug(slug, true));
      this.fillForm(lesson);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lessonEditor.errorNotFound'));
      await this.router.navigate(['/', this.language.current(), 'tutorial']);
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  private fillForm(lesson: LessonDetail): void {
    this.editId = lesson.id;
    this.moduleId = lesson.moduleId;
    this.lessonId.set(lesson.id);
    this.form.patchValue({
      title: lesson.title,
      summary: lesson.summary ?? '',
      status: lesson.status,
      difficulty: toDifficultyControl(lesson.difficulty),
    });

    const source = lesson.contentBlocks?.length
      ? [...lesson.contentBlocks].sort((a, b) => a.order - b.order)
      : lesson.bodyMarkdown
        ? [{ id: -1, order: 0, type: 'markdown', markdown: lesson.bodyMarkdown } as ContentBlock]
        : [];

    const blocks = source.map((b) => fromContentBlock(b));
    this.store.setBlocks(blocks.length ? blocks : [makeBlock('markdown')]);
  }

  // --- Palette : insertion de blocs -------------------------------------------

  /** Insertion au clic depuis la palette (le drawer est refermé par la palette). */
  protected onPaletteInsert(item: PaletteItem): void {
    this.store.append(this.blockFromPaletteItem(item));
  }

  /** API publique conservée pour l'aperçu/tests : ajoute un bloc de base. */
  protected addBlock(type: ContentBlockType): void {
    this.store.append(makeBlock(type));
  }

  /** Matérialise un item de palette (callout pré-rempli i18n ou bloc de base). */
  private blockFromPaletteItem(item: PaletteItem): EditableBlock {
    return item.kind === 'callout' && item.variant
      ? makeBlock('callout', calloutSeed(item.variant, (key) => this.translate.instant(key)))
      : makeBlock(item.blockType);
  }

  /** Insère un item de palette à une position donnée (drag-to-canvas). */
  private insertPaletteItemAt(item: PaletteItem, index: number): void {
    this.store.insertAt(this.blockFromPaletteItem(item), index);
    this.palette()?.closeDrawer();
  }

  // --- Réordonnancement : DnD + boutons a11y ---------------------------------

  /**
   * Drop sur le canvas : soit un réordonnancement interne, soit l'insertion d'un
   * item venant de la palette (conteneur source différent).
   */
  protected onCanvasDrop(event: CdkDragDrop<EditableBlock[]>): void {
    if (event.previousContainer !== event.container) {
      const item = event.item.data as PaletteItem;
      if (item?.kind) this.insertPaletteItemAt(item, event.currentIndex);
      return;
    }
    if (event.previousIndex === event.currentIndex) return;
    this.store.reorder(event.previousIndex, event.currentIndex);
  }

  /**
   * Drop sur la zone de queue : insère un item de palette en fin de canvas. Un
   * réordonnancement interne déposé ici retombe en fin de liste également.
   */
  protected onTailDrop(event: CdkDragDrop<unknown>): void {
    if (event.previousContainer === event.container) return;
    const item = event.item.data as PaletteItem;
    if (item?.kind) this.insertPaletteItemAt(item, this.store.blocks().length);
  }

  // --- Helpers de template -----------------------------------------------------

  /**
   * Libellé secondaire affiché dans l'en-tête d'un bloc (replié ou non) : titre
   * vidéo, heading de callout, nom de fichier code, ou vide. Aide au repérage
   * lors du réordonnancement de longues leçons.
   */
  protected blockLabel(block: EditableBlock): string {
    switch (block.type) {
      case 'video':
        return block.videoTitle.value.trim();
      case 'callout': {
        const heading = block.heading.value.trim();
        if (heading) return heading;
        const variant = getCalloutVariant(block.calloutVariant.value);
        return variant ? this.translate.instant(variant.nameKey) : '';
      }
      case 'code':
        return block.fileName.value.trim();
      default:
        return '';
    }
  }

  /** Aperçu rich d'un bloc callout dans le canvas de l'éditeur. */
  protected calloutPreview(block: EditableBlock): ContentBlock {
    return toContentBlock(block, 0);
  }

  protected videoPreview(block: EditableBlock): ContentBlock {
    return toContentBlock(block, 0);
  }

  protected trackBlock(_index: number, block: EditableBlock): number {
    return block.uid;
  }

  protected togglePreview(): void {
    this.showPreview.update((v) => !v);
  }

  // --- Soumission --------------------------------------------------------------

  protected async submit(): Promise<void> {
    if (this.submitting()) return;

    this.form.markAllAsTouched();
    if (this.form.invalid || !this.store.blocksValid()) {
      this.store.markAllTouched();
      this.toaster.error(this.translate.instant('tutorial.lessonEditor.blocksInvalid'));
      return;
    }

    this.submitting.set(true);
    const raw = this.form.getRawValue();
    const blocks = this.store.toInputs();

    try {
      if (this.isEdit() && this.editId != null) {
        const req: UpdateLessonRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          blocks,
          status: raw.status,
          difficulty: fromDifficultyControl(raw.difficulty),
        };
        await firstValueFrom(this.lessonService.update(this.editId, req));
        this.toaster.success(this.translate.instant('tutorial.lessonEditor.updated'));
        await this.router.navigate(['/', this.language.current(), 'tutorial', 'lecon', this.editSlug]);
      } else if (this.moduleId != null) {
        const req: CreateLessonRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          blocks,
          publish: raw.publish,
          difficulty: fromDifficultyControl(raw.difficulty),
        };
        const res = await firstValueFrom(this.lessonService.create(this.moduleId, req));
        this.toaster.success(this.translate.instant('tutorial.lessonEditor.created'));
        await this.router.navigate(res.data ? ['/', this.language.current(), 'tutorial', 'lecon', res.data] : ['/', this.language.current(), 'tutorial']);
      }
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lessonEditor.errorGeneric'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  protected async remove(): Promise<void> {
    if (this.editId == null || !this.auth.isAdminSignal()) return;
    this.submitting.set(true);
    try {
      await firstValueFrom(this.lessonService.delete(this.editId));
      this.toaster.success(this.translate.instant('tutorial.lessonEditor.deleted'));
      await this.router.navigate(['/', this.language.current(), 'tutorial']);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lessonEditor.errorDelete'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  // --- Historique de versions ------------------------------------------------

  /** Recharge la leçon (après restauration de version). */
  protected async reloadLesson(): Promise<void> {
    if (!this.editSlug) return;
    await this.loadLesson(this.editSlug);
  }
}
