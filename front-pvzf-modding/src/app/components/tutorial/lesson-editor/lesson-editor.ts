import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  WritableSignal,
  computed,
  inject,
  signal,
} from '@angular/core';
import {
  FormBuilder,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { NgTemplateOutlet } from '@angular/common';
import {
  CdkDragDrop,
  DragDropModule,
  moveItemInArray,
} from '@angular/cdk/drag-drop';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownEditorComponent } from '../../shared/markdown-editor/markdown-editor';
import { BlockRendererComponent } from '../../shared/block-renderer/block-renderer';
import { LessonVersionHistoryComponent } from '../lesson-version-history/lesson-version-history';
import { VideoEmbedComponent } from '../../shared/video-embed/video-embed';
import { MediaImageComponent } from '../../shared/media-image/media-image';
import { MediaCompareComponent } from '../../shared/media-compare/media-compare';
import { parseVideoUrl } from '../../shared/video-embed/video-url';
import {
  CompareMedia,
  ContentBlock,
  ContentBlockInput,
  ContentBlockType,
  ContentTranslation,
  CreateLessonRequest,
  LessonDetail,
  MediaImage,
  UpdateLessonRequest,
  VideoProvider,
} from '../../../models/tutorial/tutorial.model';
import { NATIVE_NAMES } from '../../../models/i18n/i18n.model';
import { CalloutComponent } from '../../shared/callout/callout';
import {
  CALLOUT_FAMILIES,
  CalloutFamily,
  CalloutVariant,
  calloutFamilyKey,
  calloutsByFamily,
  getCalloutVariant,
} from '../../../models/tutorial/callout-catalog';

const TITLE_MIN = 3;
const TITLE_MAX = 160;
const SUMMARY_MAX = 300;
const MARKDOWN_MAX = 80_000;
const CODE_MAX = 40_000;
const VIDEO_TITLE_MAX = 200;
const HEADING_MAX = 160;
const CAPTION_MAX = 300;
const ALT_MAX = 300;
const LABEL_MAX = 80;
const GALLERY_MAX = 12;

interface LanguageOption {
  value: string;
  label: string;
}

/** Ligne d'image éditable (bloc image/gallery) : url + caption + alt. */
interface EditableImage {
  uid: number;
  url: FormControl<string>;
  caption: FormControl<string>;
  alt: FormControl<string>;
  /** Upload en cours pour cette ligne. */
  uploading: WritableSignal<boolean>;
}

/** Bloc éditable (état interne) : un FormControl par champ saisissable. */
interface EditableBlock {
  /** Identité locale stable pour le tracking @for + DnD. */
  uid: number;
  /** id back si bloc existant (réutilisé en mise à jour). */
  id?: number;
  type: ContentBlockType;
  // markdown
  markdown: FormControl<string>;
  // code
  code: FormControl<string>;
  language: FormControl<string>;
  fileName: FormControl<string>;
  // video
  videoUrl: FormControl<string>;
  videoTitle: FormControl<string>;
  // callout
  calloutVariant: FormControl<string>;
  heading: FormControl<string>;
  // image / gallery
  images: WritableSignal<EditableImage[]>;
  // compare
  beforeUrl: FormControl<string>;
  afterUrl: FormControl<string>;
  beforeLabel: FormControl<string>;
  afterLabel: FormControl<string>;
  beforeUploading: WritableSignal<boolean>;
  afterUploading: WritableSignal<boolean>;
}

let nextBlockUid = 0;
let nextImageUid = 0;

@Component({
  selector: 'app-tutorial-lesson-editor',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    NgTemplateOutlet,
    DragDropModule,
    MarkdownEditorComponent,
    BlockRendererComponent,
    LessonVersionHistoryComponent,
    VideoEmbedComponent,
    CalloutComponent,
    MediaImageComponent,
    MediaCompareComponent,
    TranslateModule,
  ],
  templateUrl: './lesson-editor.html',
  styleUrl: './lesson-editor.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LessonEditorComponent implements OnInit {

  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly lessonService = inject(LessonService);
  protected readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);

  public readonly TITLE_MIN = TITLE_MIN;
  public readonly TITLE_MAX = TITLE_MAX;
  public readonly SUMMARY_MAX = SUMMARY_MAX;
  public readonly MARKDOWN_MAX = MARKDOWN_MAX;
  public readonly CODE_MAX = CODE_MAX;
  public readonly VIDEO_TITLE_MAX = VIDEO_TITLE_MAX;
  public readonly HEADING_MAX = HEADING_MAX;
  public readonly CAPTION_MAX = CAPTION_MAX;
  public readonly ALT_MAX = ALT_MAX;
  public readonly LABEL_MAX = LABEL_MAX;
  public readonly GALLERY_MAX = GALLERY_MAX;

  /** Palette de callouts groupée par famille (accordéon de l'éditeur). */
  protected readonly calloutFamilies = CALLOUT_FAMILIES.map((family) => ({
    family,
    labelKey: calloutFamilyKey(family),
    variants: calloutsByFamily(family),
  }));

  /** Famille de palette dépliée (une seule à la fois). */
  protected readonly openFamily = signal<CalloutFamily | null>(null);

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
  protected readonly addMenuOpen = signal<boolean>(false);
  /** Annonce a11y pour les déplacements de blocs (aria-live). */
  protected readonly liveAnnounce = signal<string>('');

  protected readonly blocks = signal<EditableBlock[]>([]);

  private editId: number | null = null;
  private moduleId: number | null = null;
  private editSlug: string | null = null;

  /** Id de la leçon en édition, exposé au template (historique de versions). */
  protected readonly lessonId = signal<number | null>(null);
  /** Variantes traduites du groupe (lecture seule, alimente la liste). */
  protected readonly translations = signal<ContentTranslation[]>([]);
  /** Langue du contenu en édition (pour la liste des variantes). */
  protected readonly contentLanguage = signal<string>('');
  /** Saisie « lier une traduction » (slug cible) + état d'envoi. */
  protected readonly linkTargetSlug = signal<string>('');
  protected readonly linking = signal<boolean>(false);
  protected readonly linkPanelOpen = signal<boolean>(false);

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

  protected readonly difficultyOptions = [
    { value: '' as const, labelKey: 'tutorial.lessonEditor.difficultyNone' },
    { value: '1' as const, labelKey: 'tutorial.lessonEditor.difficultyEasy' },
    { value: '2' as const, labelKey: 'tutorial.lessonEditor.difficultyMedium' },
    { value: '3' as const, labelKey: 'tutorial.lessonEditor.difficultyHard' },
  ];

  protected readonly statuses = [
    { value: 'draft' as const, labelKey: 'tutorial.lessonEditor.statusDraft' },
    { value: 'published' as const, labelKey: 'tutorial.lessonEditor.statusPublished' },
    { value: 'archived' as const, labelKey: 'tutorial.lessonEditor.statusArchived' },
  ];

  /** Aperçu live : projection des blocs éditables vers des ContentBlock rendus. */
  protected readonly previewBlocks = computed<ContentBlock[]>(() =>
    this.blocks().map((b, index) => this.toContentBlock(b, index)),
  );

  protected readonly hasBlocks = computed(() => this.blocks().length > 0);

  public get titleCtrl(): FormControl<string> {
    return this.form.get('title') as FormControl<string>;
  }

  async ngOnInit(): Promise<void> {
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
      await this.router.navigate(['/tutorial']);
      return;
    }
    // Nouvelle leçon : démarre avec un bloc Markdown vide.
    this.blocks.set([this.makeBlock('markdown')]);
  }

  private async loadLesson(slug: string): Promise<void> {
    this.loading.set(true);
    try {
      const lesson = await firstValueFrom(this.lessonService.getBySlug(slug, true));
      this.fillForm(lesson);
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.lessonEditor.errorNotFound'));
      await this.router.navigate(['/tutorial']);
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  private fillForm(lesson: LessonDetail): void {
    this.editId = lesson.id;
    this.moduleId = lesson.moduleId;
    this.lessonId.set(lesson.id);
    this.translations.set(lesson.translations ?? []);
    this.contentLanguage.set(lesson.language);
    this.form.patchValue({
      title: lesson.title,
      summary: lesson.summary ?? '',
      status: lesson.status,
      difficulty: this.toDifficultyControl(lesson.difficulty),
    });

    const source = lesson.contentBlocks?.length
      ? [...lesson.contentBlocks].sort((a, b) => a.order - b.order)
      : lesson.bodyMarkdown
        ? [{ id: -1, order: 0, type: 'markdown', markdown: lesson.bodyMarkdown } as ContentBlock]
        : [];

    const blocks = source.map((b) => this.fromContentBlock(b));
    this.blocks.set(blocks.length ? blocks : [this.makeBlock('markdown')]);
  }

  // --- Construction / mapping de blocs ---------------------------------------

  private makeBlock(type: ContentBlockType, seed?: Partial<ContentBlock>): EditableBlock {
    return {
      uid: nextBlockUid++,
      // id négatif = bloc synthétisé/non persisté : on ne le renvoie pas au back.
      id: seed?.id != null && seed.id >= 0 ? seed.id : undefined,
      type,
      markdown: this.fb.control(seed?.markdown ?? '', {
        nonNullable: true,
        validators: [Validators.maxLength(MARKDOWN_MAX)],
      }),
      code: this.fb.control(seed?.code ?? '', {
        nonNullable: true,
        validators: [Validators.maxLength(CODE_MAX)],
      }),
      language: this.fb.control(seed?.language ?? 'csharp', { nonNullable: true }),
      fileName: this.fb.control(seed?.fileName ?? '', { nonNullable: true }),
      videoUrl: this.fb.control(seed?.videoUrl ?? '', { nonNullable: true }),
      videoTitle: this.fb.control(seed?.videoTitle ?? '', {
        nonNullable: true,
        validators: [Validators.maxLength(VIDEO_TITLE_MAX)],
      }),
      calloutVariant: this.fb.control(seed?.calloutVariant ?? '', { nonNullable: true }),
      heading: this.fb.control(seed?.heading ?? '', {
        nonNullable: true,
        validators: [Validators.maxLength(HEADING_MAX)],
      }),
      images: signal<EditableImage[]>(this.seedImages(type, seed?.images)),
      beforeUrl: this.fb.control(seed?.compare?.beforeUrl ?? '', { nonNullable: true }),
      afterUrl: this.fb.control(seed?.compare?.afterUrl ?? '', { nonNullable: true }),
      beforeLabel: this.fb.control(seed?.compare?.beforeLabel ?? '', {
        nonNullable: true,
        validators: [Validators.maxLength(LABEL_MAX)],
      }),
      afterLabel: this.fb.control(seed?.compare?.afterLabel ?? '', {
        nonNullable: true,
        validators: [Validators.maxLength(LABEL_MAX)],
      }),
      beforeUploading: signal(false),
      afterUploading: signal(false),
    };
  }

  /** Construit les lignes d'image initiales (image -> 1 ligne min, gallery -> les seeds). */
  private seedImages(type: ContentBlockType, seed?: MediaImage[]): EditableImage[] {
    if (type !== 'image' && type !== 'gallery') return [];
    const source = seed?.length ? seed : [{ url: '' } as MediaImage];
    const rows = source.map((img) => this.makeImageRow(img));
    return type === 'image' ? rows.slice(0, 1) : rows;
  }

  private makeImageRow(seed?: MediaImage): EditableImage {
    return {
      uid: nextImageUid++,
      url: this.fb.control(seed?.url ?? '', { nonNullable: true }),
      caption: this.fb.control(seed?.caption ?? '', {
        nonNullable: true,
        validators: [Validators.maxLength(CAPTION_MAX)],
      }),
      alt: this.fb.control(seed?.alt ?? '', {
        nonNullable: true,
        validators: [Validators.maxLength(ALT_MAX)],
      }),
      uploading: signal(false),
    };
  }

  private fromContentBlock(block: ContentBlock): EditableBlock {
    return this.makeBlock(block.type, block);
  }

  /** Difficulté back (1..3 | null) -> valeur du <select>. */
  private toDifficultyControl(value: number | null | undefined): '' | '1' | '2' | '3' {
    return value === 1 || value === 2 || value === 3 ? (String(value) as '1' | '2' | '3') : '';
  }

  /** Valeur du <select> -> difficulté back (1..3 | undefined si « aucune »). */
  private fromDifficultyControl(value: string): number | undefined {
    return value ? Number(value) : undefined;
  }

  /** Projette un bloc éditable vers un ContentBlock (preview/lecture). */
  private toContentBlock(block: EditableBlock, index: number): ContentBlock {
    const base: ContentBlock = { id: block.id ?? -(index + 1), order: index, type: block.type };
    switch (block.type) {
      case 'markdown':
        return { ...base, markdown: block.markdown.value };
      case 'code':
        return {
          ...base,
          code: block.code.value,
          language: block.language.value,
          fileName: block.fileName.value.trim() || undefined,
        };
      case 'video': {
        const parsed = parseVideoUrl(block.videoUrl.value);
        return {
          ...base,
          videoUrl: block.videoUrl.value.trim() || undefined,
          videoTitle: block.videoTitle.value.trim() || undefined,
          videoProvider: parsed?.provider,
          videoId: parsed?.videoId,
        };
      }
      case 'callout':
        return {
          ...base,
          calloutVariant: block.calloutVariant.value || undefined,
          heading: block.heading.value.trim() || undefined,
          markdown: block.markdown.value,
        };
      case 'image':
      case 'gallery':
        return { ...base, images: this.collectImages(block) };
      case 'compare':
        return { ...base, compare: this.collectCompare(block) };
      default:
        return base;
    }
  }

  /** Lignes d'image -> MediaImage[] (urls non vides uniquement). */
  private collectImages(block: EditableBlock): MediaImage[] {
    return block.images()
      .map((row) => {
        const url = row.url.value.trim();
        if (!url) return null;
        const img: MediaImage = { url };
        const caption = row.caption.value.trim();
        const alt = row.alt.value.trim();
        if (caption) img.caption = caption;
        if (alt) img.alt = alt;
        return img;
      })
      .filter((img): img is MediaImage => img !== null);
  }

  private collectCompare(block: EditableBlock): CompareMedia {
    const compare: CompareMedia = {
      beforeUrl: block.beforeUrl.value.trim(),
      afterUrl: block.afterUrl.value.trim(),
    };
    const beforeLabel = block.beforeLabel.value.trim();
    const afterLabel = block.afterLabel.value.trim();
    if (beforeLabel) compare.beforeLabel = beforeLabel;
    if (afterLabel) compare.afterLabel = afterLabel;
    return compare;
  }

  /** Projette un bloc éditable vers le DTO d'entrée envoyé au back. */
  private toInput(block: EditableBlock, index: number): ContentBlockInput {
    const base: ContentBlockInput = { order: index, type: block.type };
    if (block.id != null) base.id = block.id;
    switch (block.type) {
      case 'markdown':
        return { ...base, markdown: block.markdown.value };
      case 'code':
        return {
          ...base,
          code: block.code.value,
          language: block.language.value,
          fileName: block.fileName.value.trim() || undefined,
        };
      case 'video': {
        const parsed = parseVideoUrl(block.videoUrl.value);
        return {
          ...base,
          videoUrl: block.videoUrl.value.trim() || undefined,
          videoTitle: block.videoTitle.value.trim(),
          videoProvider: parsed?.provider,
          videoId: parsed?.videoId,
        };
      }
      case 'callout':
        return {
          ...base,
          calloutVariant: block.calloutVariant.value || undefined,
          heading: block.heading.value.trim() || undefined,
          markdown: block.markdown.value,
        };
      case 'image':
      case 'gallery':
        return { ...base, images: this.collectImages(block) };
      case 'compare':
        return { ...base, compare: this.collectCompare(block) };
      default:
        return base;
    }
  }

  // --- Menu « + Ajouter un bloc » --------------------------------------------

  protected toggleAddMenu(): void {
    this.addMenuOpen.update((v) => !v);
  }

  protected addBlock(type: ContentBlockType): void {
    this.blocks.update((list) => [...list, this.makeBlock(type)]);
    this.addMenuOpen.set(false);
  }

  // --- Palette de callouts ---------------------------------------------------

  protected toggleFamily(family: CalloutFamily): void {
    this.openFamily.update((current) => (current === family ? null : family));
  }

  /**
   * Insère un callout pré-rempli avec le heading + le corps d'exemple de la
   * variante (résolus depuis i18n). Un clic = bloc prêt à éditer.
   */
  protected insertCallout(variant: CalloutVariant): void {
    const seed: Partial<ContentBlock> = {
      type: 'callout',
      calloutVariant: variant.id,
      heading: this.translate.instant(variant.headingKey),
      markdown: this.translate.instant(variant.sampleKey),
    };
    this.blocks.update((list) => [...list, this.makeBlock('callout', seed)]);
    this.addMenuOpen.set(false);
  }

  /** Aperçu rich d'un bloc callout dans le canvas de l'éditeur. */
  protected calloutPreview(block: EditableBlock): ContentBlock {
    return this.toContentBlock(block, 0);
  }

  protected removeBlock(uid: number): void {
    this.blocks.update((list) => list.filter((b) => b.uid !== uid));
    this.announce('tutorial.lessonEditor.blockDeleted');
  }

  // --- Réordonnancement : DnD + boutons a11y ---------------------------------

  protected dropBlock(event: CdkDragDrop<EditableBlock[]>): void {
    if (event.previousIndex === event.currentIndex) return;
    const reordered = [...this.blocks()];
    moveItemInArray(reordered, event.previousIndex, event.currentIndex);
    this.blocks.set(reordered);
    this.announcePosition(event.currentIndex);
  }

  protected moveUp(index: number): void {
    if (index <= 0) return;
    this.swap(index, index - 1);
  }

  protected moveDown(index: number): void {
    if (index >= this.blocks().length - 1) return;
    this.swap(index, index + 1);
  }

  private swap(from: number, to: number): void {
    const reordered = [...this.blocks()];
    moveItemInArray(reordered, from, to);
    this.blocks.set(reordered);
    this.announcePosition(to);
  }

  private announcePosition(index: number): void {
    this.liveAnnounce.set(
      this.translate.instant('tutorial.lessonEditor.blockMoved', { position: index + 1 }),
    );
  }

  private announce(key: string): void {
    this.liveAnnounce.set(this.translate.instant(key));
  }

  // --- Aperçu ----------------------------------------------------------------

  protected togglePreview(): void {
    this.showPreview.update((v) => !v);
  }

  // --- Validation / soumission -----------------------------------------------

  protected blockHasError(block: EditableBlock): boolean {
    if (block.type === 'markdown') return block.markdown.invalid;
    if (block.type === 'code') return block.code.invalid;
    if (block.type === 'video') {
      const url = block.videoUrl.value.trim();
      return !block.videoTitle.value.trim() || block.videoTitle.invalid || (!!url && !parseVideoUrl(url));
    }
    if (block.type === 'callout') {
      return !getCalloutVariant(block.calloutVariant.value) || block.heading.invalid || block.markdown.invalid;
    }
    if (block.type === 'image') {
      const rows = block.images();
      const first = rows[0];
      return !first || !first.url.value.trim() || rows.some((r) => r.caption.invalid || r.alt.invalid);
    }
    if (block.type === 'gallery') {
      const rows = block.images();
      const filled = rows.filter((r) => r.url.value.trim());
      return filled.length === 0 || filled.length > GALLERY_MAX || rows.some((r) => r.caption.invalid || r.alt.invalid);
    }
    if (block.type === 'compare') {
      return (
        !block.beforeUrl.value.trim() ||
        !block.afterUrl.value.trim() ||
        block.beforeLabel.invalid ||
        block.afterLabel.invalid
      );
    }
    return false;
  }

  private blocksValid(): boolean {
    const list = this.blocks();
    if (list.length === 0) return false;
    return list.every((b) => !this.blockHasError(b) && !this.isEmptyBlock(b));
  }

  private isEmptyBlock(block: EditableBlock): boolean {
    if (block.type === 'markdown') return block.markdown.value.trim().length === 0;
    if (block.type === 'code') return block.code.value.trim().length === 0;
    if (block.type === 'video') return block.videoUrl.value.trim().length === 0;
    if (block.type === 'callout') return block.markdown.value.trim().length === 0;
    if (block.type === 'image' || block.type === 'gallery') {
      return block.images().every((r) => r.url.value.trim().length === 0);
    }
    if (block.type === 'compare') {
      return block.beforeUrl.value.trim().length === 0 && block.afterUrl.value.trim().length === 0;
    }
    return false;
  }

  protected videoPreview(block: EditableBlock): ContentBlock {
    return this.toContentBlock(block, 0);
  }

  // --- Blocs média (image / gallery / compare) -------------------------------

  protected trackImage(_index: number, row: EditableImage): number {
    return row.uid;
  }

  protected addImageRow(block: EditableBlock): void {
    if (block.images().length >= GALLERY_MAX) return;
    block.images.update((rows) => [...rows, this.makeImageRow()]);
  }

  protected removeImageRow(block: EditableBlock, uid: number): void {
    block.images.update((rows) =>
      rows.length <= 1 ? rows : rows.filter((r) => r.uid !== uid),
    );
  }

  protected moveImageUp(block: EditableBlock, index: number): void {
    if (index <= 0) return;
    block.images.update((rows) => {
      const next = [...rows];
      moveItemInArray(next, index, index - 1);
      return next;
    });
  }

  protected moveImageDown(block: EditableBlock, index: number): void {
    if (index >= block.images().length - 1) return;
    block.images.update((rows) => {
      const next = [...rows];
      moveItemInArray(next, index, index + 1);
      return next;
    });
  }

  protected canAddImage(block: EditableBlock): boolean {
    return block.images().length < GALLERY_MAX;
  }

  /** Upload d'un fichier vers une ligne d'image ; renseigne l'url au succès. */
  protected async onImageFile(block: EditableBlock, row: EditableImage, event: Event): Promise<void> {
    const file = this.takeFile(event);
    if (!file) return;
    row.uploading.set(true);
    try {
      const { url } = await firstValueFrom(this.lessonService.uploadMedia(file));
      row.url.setValue(url);
    } catch (error: any) {
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.lessonEditor.media.uploadFailed'));
    } finally {
      row.uploading.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Upload pour un cote (before/after) du bloc compare. */
  protected async onCompareFile(block: EditableBlock, side: 'before' | 'after', event: Event): Promise<void> {
    const file = this.takeFile(event);
    if (!file) return;
    const flag = side === 'before' ? block.beforeUploading : block.afterUploading;
    const control = side === 'before' ? block.beforeUrl : block.afterUrl;
    flag.set(true);
    try {
      const { url } = await firstValueFrom(this.lessonService.uploadMedia(file));
      control.setValue(url);
    } catch (error: any) {
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.lessonEditor.media.uploadFailed'));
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

  /** Apercu live d'une seule image (bloc image). */
  protected imagePreview(row: EditableImage): MediaImage {
    return {
      url: row.url.value.trim(),
      caption: row.caption.value.trim() || undefined,
      alt: row.alt.value.trim() || undefined,
    };
  }

  /** Apercu live du bloc compare (null si une url manque). */
  protected comparePreview(block: EditableBlock): CompareMedia | null {
    const before = block.beforeUrl.value.trim();
    const after = block.afterUrl.value.trim();
    if (!before || !after) return null;
    return this.collectCompare(block);
  }

  protected async submit(): Promise<void> {
    if (this.submitting()) return;

    this.form.markAllAsTouched();
    if (this.form.invalid || !this.blocksValid()) {
      this.blocks().forEach((b) => {
        b.markdown.markAsTouched();
        b.code.markAsTouched();
        b.videoTitle.markAsTouched();
        b.videoUrl.markAsTouched();
        b.beforeUrl.markAsTouched();
        b.afterUrl.markAsTouched();
        b.images().forEach((r) => {
          r.url.markAsTouched();
          r.caption.markAsTouched();
          r.alt.markAsTouched();
        });
      });
      this.toaster.error(this.translate.instant('tutorial.lessonEditor.blocksInvalid'));
      return;
    }

    this.submitting.set(true);
    const raw = this.form.getRawValue();
    const blocks = this.blocks().map((b, i) => this.toInput(b, i));

    try {
      if (this.isEdit() && this.editId != null) {
        const req: UpdateLessonRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          blocks,
          status: raw.status,
          difficulty: this.fromDifficultyControl(raw.difficulty),
        };
        await firstValueFrom(this.lessonService.update(this.editId, req));
        this.toaster.success(this.translate.instant('tutorial.lessonEditor.updated'));
        await this.router.navigate(['/tutorial/lecon', this.editSlug]);
      } else if (this.moduleId != null) {
        const req: CreateLessonRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          blocks,
          publish: raw.publish,
          difficulty: this.fromDifficultyControl(raw.difficulty),
        };
        const res = await firstValueFrom(this.lessonService.create(this.moduleId, req));
        this.toaster.success(this.translate.instant('tutorial.lessonEditor.created'));
        await this.router.navigate(res.data ? ['/tutorial/lecon', res.data] : ['/tutorial']);
      }
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.lessonEditor.errorGeneric'));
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
      await this.router.navigate(['/tutorial']);
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.lessonEditor.errorDelete'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  protected trackBlock(_index: number, block: EditableBlock): number {
    return block.uid;
  }

  // --- Traductions liées + historique ----------------------------------------

  protected nativeName(language: string): string {
    return NATIVE_NAMES[language] ?? language;
  }

  protected toggleLinkPanel(): void {
    this.linkPanelOpen.update((v) => !v);
  }

  protected onLinkTargetInput(event: Event): void {
    this.linkTargetSlug.set((event.target as HTMLInputElement).value);
  }

  /** Rattache cette leçon au groupe de traductions de la leçon cible (MODDER+). */
  protected async linkTranslation(): Promise<void> {
    const target = this.linkTargetSlug().trim();
    if (this.editId == null || !target || this.linking()) return;

    this.linking.set(true);
    try {
      await firstValueFrom(this.lessonService.linkTranslation(this.editId, target));
      this.toaster.success(this.translate.instant('tutorial.translations.linkSuccess'));
      this.linkTargetSlug.set('');
      this.linkPanelOpen.set(false);
      await this.reloadLesson();
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.translations.linkError'));
    } finally {
      this.linking.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Recharge la leçon (après restauration de version ou liaison de traduction). */
  protected async reloadLesson(): Promise<void> {
    if (!this.editSlug) return;
    await this.loadLesson(this.editSlug);
  }
}
