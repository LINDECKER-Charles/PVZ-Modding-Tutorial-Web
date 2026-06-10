import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  HostListener,
  OnInit,
  WritableSignal,
  computed,
  inject,
  signal,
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
import { IconComponent } from '../../shared/icon/icon.component';
import { LessonVersionHistoryComponent } from '../lesson-version-history/lesson-version-history';
import { VideoEmbedComponent } from '../../shared/video-embed/video-embed';
import { MediaImageComponent } from '../../shared/media-image/media-image';
import { MediaCompareComponent } from '../../shared/media-compare/media-compare';
import { ImageUploadComponent } from '../../shared/image-upload/image-upload';
import { UploadedImage } from '../../../services/request/forum/forum-media.service';
import { parseVideoUrl } from '../../shared/video-embed/video-url';
import { spriteAvif, spriteWebp } from '../../../services/utils/sprite-derivatives';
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
} from '../../../models/tutorial/tutorial.model';
import { canonicalLanguage, DEFAULT_LANGUAGE, NATIVE_NAMES, SUPPORTED_LANGUAGES } from '../../../models/i18n/i18n.model';
import { CalloutComponent } from '../../shared/callout/callout';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { PageHeadComponent } from '../../shared/page-head/page-head';
import { SunPickerComponent } from '../../shared/sun-picker/sun-picker';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { LanguageService } from '../../../services/core/language';
import { apiErrorMessage } from '../../../core/api-error';
import {
  CALLOUT_FAMILIES,
  CalloutFamily,
  CalloutVariant,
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

/** Familles de la palette de création visuelle (#12). Regroupe les blocs de base
 *  ET les variantes de callout sous une taxonomie unique. */
type PaletteFamily = 'Structure' | 'Pedagogy' | 'Alert' | 'Media' | 'Lore';

/**
 * Item de palette : soit un type de bloc simple (`block`), soit une variante de
 * callout pré-remplie (`callout`). Insérable au clic ou par drag-to-canvas.
 */
interface PaletteItem {
  /** Identité stable pour le tracking @for et le payload de drag. */
  id: string;
  kind: 'block' | 'callout';
  /** Type de bloc à créer (les callouts produisent un bloc 'callout'). */
  blockType: ContentBlockType;
  /** Variante de callout (kind === 'callout'). */
  variant?: CalloutVariant;
  /** Asset d'icône (sprite PvZ). */
  icon: string;
  /** Dérivés optimisés de l'icône (null si la source n'est pas un PNG). */
  iconAvif: string | null;
  iconWebp: string | null;
  /** Clé i18n du libellé court. */
  nameKey: string;
}

interface PaletteGroup {
  family: PaletteFamily;
  labelKey: string;
  items: PaletteItem[];
}

/** Ordre d'affichage des familles dans la palette. */
const PALETTE_FAMILY_ORDER: readonly PaletteFamily[] = ['Structure', 'Pedagogy', 'Alert', 'Media', 'Lore'];

/** Icônes des blocs de base (réutilisent les sprites de charte). */
const BLOCK_ICONS: Readonly<Record<string, string>> = {
  markdown: 'assets/pvzf/book.png',
  code: 'assets/pvzf/panneau.png',
  video: 'assets/pvzf/bubble.png',
  image: 'assets/pvzf/parchemin.png',
  gallery: 'assets/pvzf/parchemin.png',
  compare: 'assets/pvzf/arrow.png',
};

/** Famille de palette d'accueil de chaque type de bloc de base. */
const BLOCK_FAMILY: Readonly<Record<string, PaletteFamily>> = {
  markdown: 'Structure',
  code: 'Structure',
  video: 'Media',
  image: 'Media',
  gallery: 'Media',
  compare: 'Media',
};

/** Mappe une famille de callout (catalogue) vers une famille de palette. */
function calloutFamilyToPalette(family: CalloutFamily): PaletteFamily {
  return family === 'Pedagogy' ? 'Pedagogy' : family === 'Alert' ? 'Alert' : family === 'Lore' ? 'Lore' : 'Structure';
}

/** Ligne d'image éditable (bloc image/gallery) : url + caption + alt + variantes Sharp. */
interface EditableImage {
  uid: number;
  url: FormControl<string>;
  caption: FormControl<string>;
  alt: FormControl<string>;
  /** Upload en cours pour cette ligne. */
  uploading: WritableSignal<boolean>;
  /** Variantes responsive (srcset/width/height) capturées à l'upload, non éditables. */
  variants: WritableSignal<ImageVariants>;
}

/** Champs responsive optionnels d'une image (issus de l'upload Sharp). */
interface ImageVariants {
  srcset?: string;
  width?: number;
  height?: number;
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
    ImageUploadComponent,
    CheckboxComponent,
    PageHeadComponent,
    SunPickerComponent,
    EmptyStateComponent,
    IconComponent,
    TranslateModule, LocLinkPipe],
  templateUrl: './lesson-editor.html',
  styleUrl: './lesson-editor.css',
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

  /**
   * Palette de création visuelle (#12) : familles regroupant les blocs de base
   * ET les variantes de callout. Source unique pour l'aside persistant + le drawer.
   */
  protected readonly paletteGroups: readonly PaletteGroup[] = this.buildPaletteGroups();

  /** Familles dépliées dans l'accordéon de la palette (multi-ouverture). */
  protected readonly openFamilies = signal<ReadonlySet<PaletteFamily>>(
    new Set<PaletteFamily>(PALETTE_FAMILY_ORDER),
  );

  /** Drawer de palette ouvert (écrans étroits ; aside fixe sur desktop). */
  protected readonly paletteDrawerOpen = signal<boolean>(false);

  /** uids des blocs repliés (#13) : corps masqué, en-tête seul. */
  protected readonly collapsedBlocks = signal<ReadonlySet<number>>(new Set<number>());

  /** Construit les groupes de la palette à partir des blocs de base + du catalogue de callouts. */
  private buildPaletteGroups(): PaletteGroup[] {
    const baseBlocks: ContentBlockType[] = ['markdown', 'code', 'video', 'image', 'gallery', 'compare'];
    const groups = new Map<PaletteFamily, PaletteItem[]>(
      PALETTE_FAMILY_ORDER.map((f) => [f, [] as PaletteItem[]]),
    );

    for (const type of baseBlocks) {
      groups.get(BLOCK_FAMILY[type])!.push({
        id: `block:${type}`,
        kind: 'block',
        blockType: type,
        icon: BLOCK_ICONS[type],
        iconAvif: spriteAvif(BLOCK_ICONS[type]),
        iconWebp: spriteWebp(BLOCK_ICONS[type]),
        nameKey: `tutorial.lessonEditor.blockType.${type}`,
      });
    }

    for (const family of CALLOUT_FAMILIES) {
      for (const variant of calloutsByFamily(family)) {
        groups.get(calloutFamilyToPalette(family))!.push({
          id: `callout:${variant.id}`,
          kind: 'callout',
          blockType: 'callout',
          variant,
          icon: variant.icon,
          iconAvif: spriteAvif(variant.icon),
          iconWebp: spriteWebp(variant.icon),
          nameKey: variant.nameKey,
        });
      }
    }

    return PALETTE_FAMILY_ORDER.map((family) => ({
      family,
      labelKey: `tutorial.lessonEditor.family.${family}`,
      items: groups.get(family)!,
    })).filter((g) => g.items.length > 0);
  }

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
  /** Annonce a11y pour les déplacements de blocs (aria-live). */
  protected readonly liveAnnounce = signal<string>('');

  protected readonly blocks = signal<EditableBlock[]>([]);

  private editId: number | null = null;
  private moduleId: number | null = null;
  /** Slug en édition (lien « Live preview » vers la leçon réelle). */
  protected editSlug: string | null = null;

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

  /**
   * Langues du groupe encore sans variante (#14) : langues supportées moins la
   * langue courante et celles déjà liées. Guide l'auteur sur les traductions à créer.
   */
  protected readonly missingLanguages = computed<string[]>(() => {
    const covered = new Set<string>([this.contentLanguage(), ...this.translations().map((t) => t.language)]);
    return SUPPORTED_LANGUAGES.filter((lang) => !covered.has(lang));
  });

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
    // PP-T3 : langue du mini-cours (création). En édition, immuable (utiliser « Traduire »).
    language: this.fb.control<string>(DEFAULT_LANGUAGE, { nonNullable: true }),
  });

  /** Langues sélectionnables (création d'un mini-cours), nom natif résolu. */
  protected readonly languageOptions: readonly LanguageOption[] = SUPPORTED_LANGUAGES.map((code) => ({
    value: code,
    label: NATIVE_NAMES[code] ?? code,
  }));

  /** Cible « Traduire » : langue de la copie + état du panneau/envoi (PP-T3). */
  protected readonly translatePanelOpen = signal<boolean>(false);
  protected readonly translateTargetLang = signal<string>('');
  protected readonly translating = signal<boolean>(false);

  /**
   * Langues vers lesquelles on peut encore traduire (PP-T3) : supportées moins la
   * langue courante et celles déjà présentes dans le groupe.
   */
  protected readonly translatableLanguages = computed<string[]>(() => {
    const covered = new Set<string>([this.contentLanguage(), ...this.translations().map((t) => t.language)]);
    return SUPPORTED_LANGUAGES.filter((lang) => !covered.has(lang));
  });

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
    // Nouvelle leçon : démarre avec un bloc Markdown vide + langue pré-remplie sur l'interface
    // (PP-T3). Le back applique la langue par défaut du module si le champ était omis ; côté
    // front on amorce sur la langue d'interface, l'auteur choisit explicitement via le <select>.
    this.blocks.set([this.makeBlock('markdown')]);
    const preset = canonicalLanguage(this.language.current()) ?? DEFAULT_LANGUAGE;
    this.form.get('language')!.setValue(preset);
    this.contentLanguage.set(preset);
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
    this.translations.set(lesson.translations ?? []);
    this.contentLanguage.set(lesson.language);
    this.form.patchValue({
      title: lesson.title,
      summary: lesson.summary ?? '',
      status: lesson.status,
      difficulty: this.toDifficultyControl(lesson.difficulty),
      language: lesson.language,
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
      variants: signal<ImageVariants>({
        srcset: seed?.srcset,
        width: seed?.width,
        height: seed?.height,
      }),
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
        const { srcset, width, height } = row.variants();
        if (srcset) img.srcset = srcset;
        if (width) img.width = width;
        if (height) img.height = height;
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

  // --- Palette de création visuelle (#12) ------------------------------------

  protected isFamilyOpen(family: PaletteFamily): boolean {
    return this.openFamilies().has(family);
  }

  protected toggleFamily(family: PaletteFamily): void {
    this.openFamilies.update((set) => {
      const next = new Set(set);
      if (next.has(family)) next.delete(family);
      else next.add(family);
      return next;
    });
  }

  protected togglePaletteDrawer(): void {
    this.paletteDrawerOpen.update((v) => !v);
  }

  /** Echap referme le drawer palette (a11y mobile : pas de focus piégé hors écran). */
  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    if (this.paletteDrawerOpen()) {
      this.paletteDrawerOpen.set(false);
    }
  }

  /** Insère l'item de palette (clic ou drop) ; sur écran étroit, referme le drawer. */
  protected insertPaletteItem(item: PaletteItem): void {
    if (item.kind === 'callout' && item.variant) {
      this.appendCalloutBlock(item.variant);
    } else {
      this.appendBlock(item.blockType);
    }
    this.paletteDrawerOpen.set(false);
  }

  /** Insère un item de palette à une position donnée (drag-to-canvas). */
  private insertPaletteItemAt(item: PaletteItem, index: number): void {
    const block =
      item.kind === 'callout' && item.variant
        ? this.makeBlock('callout', this.calloutSeed(item.variant))
        : this.makeBlock(item.blockType);
    this.blocks.update((list) => {
      const next = [...list];
      next.splice(Math.max(0, Math.min(index, next.length)), 0, block);
      return next;
    });
    this.paletteDrawerOpen.set(false);
  }

  private appendBlock(type: ContentBlockType): void {
    this.blocks.update((list) => [...list, this.makeBlock(type)]);
  }

  private appendCalloutBlock(variant: CalloutVariant): void {
    this.blocks.update((list) => [...list, this.makeBlock('callout', this.calloutSeed(variant))]);
  }

  /** Seed d'un bloc callout : variante + heading/corps d'exemple résolus i18n. */
  private calloutSeed(variant: CalloutVariant): Partial<ContentBlock> {
    return {
      type: 'callout',
      calloutVariant: variant.id,
      heading: this.translate.instant(variant.headingKey),
      markdown: this.translate.instant(variant.sampleKey),
    };
  }

  /** API publique conservée pour l'aperçu/tests : ajoute un bloc de base. */
  protected addBlock(type: ContentBlockType): void {
    this.appendBlock(type);
  }


  // --- Repli des blocs (#13) -------------------------------------------------

  protected isCollapsed(uid: number): boolean {
    return this.collapsedBlocks().has(uid);
  }

  protected toggleBlockCollapse(uid: number): void {
    this.collapsedBlocks.update((set) => {
      const next = new Set(set);
      if (next.has(uid)) next.delete(uid);
      else next.add(uid);
      return next;
    });
  }

  /** Aperçu rich d'un bloc callout dans le canvas de l'éditeur. */
  protected calloutPreview(block: EditableBlock): ContentBlock {
    return this.toContentBlock(block, 0);
  }

  protected removeBlock(uid: number): void {
    this.blocks.update((list) => list.filter((b) => b.uid !== uid));
    this.collapsedBlocks.update((set) => {
      if (!set.has(uid)) return set;
      const next = new Set(set);
      next.delete(uid);
      return next;
    });
    this.announce('tutorial.lessonEditor.blockDeleted');
  }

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
    const reordered = [...this.blocks()];
    moveItemInArray(reordered, event.previousIndex, event.currentIndex);
    this.blocks.set(reordered);
    this.announcePosition(event.currentIndex);
  }

  /**
   * Drop sur la zone de queue : insère un item de palette en fin de canvas. Un
   * réordonnancement interne déposé ici retombe en fin de liste également.
   */
  protected onTailDrop(event: CdkDragDrop<unknown>): void {
    if (event.previousContainer === event.container) return;
    const item = event.item.data as PaletteItem;
    if (item?.kind) this.insertPaletteItemAt(item, this.blocks().length);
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
  protected onCompareUploaded(block: EditableBlock, side: 'before' | 'after', image: UploadedImage): void {
    (side === 'before' ? block.beforeUrl : block.afterUrl).setValue(image.url);
    this.cdr.markForCheck();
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

  /** Apercu live d'une seule image (bloc image). */
  protected imagePreview(row: EditableImage): MediaImage {
    const { srcset, width, height } = row.variants();
    return {
      url: row.url.value.trim(),
      caption: row.caption.value.trim() || undefined,
      alt: row.alt.value.trim() || undefined,
      srcset: srcset || undefined,
      width: width || undefined,
      height: height || undefined,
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
        await this.router.navigate(['/', this.language.current(), 'tutorial', 'lecon', this.editSlug]);
      } else if (this.moduleId != null) {
        const req: CreateLessonRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          blocks,
          publish: raw.publish,
          difficulty: this.fromDifficultyControl(raw.difficulty),
          language: raw.language || undefined,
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
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.translations.linkError'));
    } finally {
      this.linking.set(false);
      this.cdr.markForCheck();
    }
  }

  // --- Traduire (duplication PP-T3) ------------------------------------------

  protected toggleTranslatePanel(): void {
    this.translatePanelOpen.update((v) => {
      const next = !v;
      // À l'ouverture, pré-sélectionne la 1re langue non couverte (si dispo).
      if (next && !this.translateTargetLang()) {
        const first = this.translatableLanguages()[0];
        if (first) this.translateTargetLang.set(first);
      }
      return next;
    });
  }

  protected onTranslateLangChange(event: Event): void {
    this.translateTargetLang.set((event.target as HTMLSelectElement).value);
  }

  /**
   * Duplique ce mini-cours dans la langue cible (PP-T3) puis ouvre l'édition de la copie.
   * Le back crée une copie brouillon (blocs inclus) dans le même groupe de traduction.
   */
  protected async translateLesson(): Promise<void> {
    const target = this.translateTargetLang().trim();
    if (this.editId == null || !target || this.translating()) return;

    this.translating.set(true);
    try {
      const res = await firstValueFrom(this.lessonService.translate(this.editId, target));
      const created = res.data;
      this.toaster.success(this.translate.instant('tutorial.translations.translateSuccess'));
      this.translatePanelOpen.set(false);
      this.translateTargetLang.set('');
      if (created?.slug) {
        await this.router.navigate(['/', this.language.current(), 'tutorial', 'lecon', created.slug, 'edit']);
      } else {
        await this.reloadLesson();
      }
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.translations.translateError'));
    } finally {
      this.translating.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Recharge la leçon (après restauration de version ou liaison de traduction). */
  protected async reloadLesson(): Promise<void> {
    if (!this.editSlug) return;
    await this.loadLesson(this.editSlug);
  }
}
