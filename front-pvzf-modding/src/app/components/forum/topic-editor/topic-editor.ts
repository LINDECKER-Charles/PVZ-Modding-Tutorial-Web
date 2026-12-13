import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  FormArray,
  FormBuilder,
  FormControl,
  FormGroup,
  FormsModule,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { TopicService } from '../../../services/request/forum/topic.service';
import { ForumCategoryService } from '../../../services/request/forum/forum-category.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { MarkdownEditorComponent } from '../../shared/markdown-editor/markdown-editor';
import { ImageUploadComponent } from '../../shared/image-upload/image-upload';
import { UploadedImage } from '../../../services/request/forum/forum-media.service';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { SelectComponent } from '../../shared/select/select.component';
import { SelectOption } from '../../shared/select/select.model';
import { languageOptions } from '../../shared/select/select-options';
import { CODE_LANGUAGE_OPTIONS } from '../../shared/code-block/code-languages';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { categoryLabelKey } from '../../../pipes/category-label.pipe';
import { apiErrorMessage } from '../../../core/api-error';
import {
  CategoryDto,
  CodeSnippetInput,
  ContentTranslation,
  CreateTopicRequest,
  TopicDetail,
  TopicType,
  UpdateTopicRequest,
} from '../../../models/forum/forum.model';
import {
  DEFAULT_LANGUAGE,
  LanguageDto,
  NATIVE_NAMES,
  SUPPORTED_LANGUAGES,
} from '../../../models/i18n/i18n.model';

const TITLE_MIN = 3;
const TITLE_MAX = 200;
const BODY_MAX = 50_000;
const MAX_TAGS = 8;
const MAX_SNIPPETS = 20;

@Component({
  selector: 'app-topic-editor',
  standalone: true,
  imports: [ReactiveFormsModule, FormsModule, RouterLink, RevealDirective, MarkdownEditorComponent, ImageUploadComponent, CheckboxComponent, SelectComponent, TranslateModule, LocLinkPipe],
  templateUrl: './topic-editor.html',
  styleUrl: './topic-editor.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopicEditorComponent implements OnInit {

  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly topicService = inject(TopicService);
  private readonly categoryService = inject(ForumCategoryService);
  private readonly auth = inject(AuthService);
  private readonly language = inject(LanguageService);
  private readonly toaster = inject(ToastService);
  private readonly markdown = inject(MarkdownService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public readonly TITLE_MIN = TITLE_MIN;
  public readonly TITLE_MAX = TITLE_MAX;
  public readonly BODY_MAX = BODY_MAX;
  public readonly MAX_TAGS = MAX_TAGS;
  public readonly MAX_SNIPPETS = MAX_SNIPPETS;

  public readonly codeLanguageOptions = CODE_LANGUAGE_OPTIONS;

  // --- État ---
  public readonly loading = signal<boolean>(false);
  public readonly submitting = signal<boolean>(false);
  public readonly categories = signal<CategoryDto[]>([]);
  public readonly isEdit = signal<boolean>(false);
  public readonly tags = signal<string[]>([]);
  public readonly bodyPreview = signal<string>('');
  /** Panneau d'upload d'image (insertion markdown dans le corps). */
  public readonly imagePanelOpen = signal<boolean>(false);

  // En création seulement : le type est éditable et soumis au gating modder.
  public readonly isModdeur = computed(() => this.auth.isModdeurSignal());

  /** Langues de contenu proposées (backend si dispo, sinon repli statique). */
  public readonly contentLanguageOptions = computed<LanguageDto[]>(() => {
    const fromApi = this.language.languages();
    if (fromApi.length > 0) return fromApi;
    return SUPPORTED_LANGUAGES.map((code) => ({
      code,
      nativeName: NATIVE_NAMES[code] ?? code,
      englishName: code,
    }));
  });

  public readonly contentLanguageSelectOptions = computed<SelectOption<string>[]>(() =>
    languageOptions(this.contentLanguageOptions()),
  );

  /** Catégorie facultative : « aucune » (null) puis catégories par id. */
  public readonly categorySelectOptions = computed<SelectOption<number | null>[]>(() => [
    { value: null, labelKey: 'forum.editor.categoryNone' },
    ...this.categories().map((category) => ({
      value: category.id,
      labelKey: categoryLabelKey(category.slug),
      label: category.name,
    })),
  ]);

  private editTopicId: number | null = null;
  private editSlug: string | null = null;

  /** Variantes traduites du topic en édition (lecture seule). */
  public readonly translations = signal<ContentTranslation[]>([]);
  public readonly editTopicSlug = signal<string | null>(null);
  public readonly linkTargetSlug = signal<string>('');
  public readonly linking = signal<boolean>(false);
  public readonly linkPanelOpen = signal<boolean>(false);
  // Le type courant, source de vérité côté composant (radio géré hors form pour
  // pouvoir le verrouiller proprement en édition).
  public readonly type = signal<TopicType>('question');

  public readonly form: FormGroup = this.fb.group({
    title: this.fb.control('', {
      nonNullable: true,
      validators: [
        Validators.required,
        Validators.minLength(TITLE_MIN),
        Validators.maxLength(TITLE_MAX),
      ],
    }),
    categoryId: this.fb.control<number | null>(null),
    bodyMarkdown: this.fb.control('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(BODY_MAX)],
    }),
    publish: this.fb.control(false, { nonNullable: true }),
    contentLanguage: this.fb.control(DEFAULT_LANGUAGE, {
      nonNullable: true,
      validators: [Validators.required],
    }),
    snippets: this.fb.array<FormGroup>([]),
  });

  public tagInput = '';

  public get snippets(): FormArray<FormGroup> {
    return this.form.get('snippets') as FormArray<FormGroup>;
  }

  public get titleCtrl(): FormControl<string> {
    return this.form.get('title') as FormControl<string>;
  }

  public get bodyCtrl(): FormControl<string> {
    return this.form.get('bodyMarkdown') as FormControl<string>;
  }

  public get contentLanguageCtrl(): FormControl<string> {
    return this.form.get('contentLanguage') as FormControl<string>;
  }

  // --- Insertion d'image (markdown) ------------------------------------------

  public toggleImagePanel(): void {
    this.imagePanelOpen.update((v) => !v);
  }

  /** Insère `![alt](url)` en fin de corps après un upload réussi. */
  public onImageUploaded(image: UploadedImage): void {
    const alt = (image.alt ?? '').replace(/[[\]]/g, '').trim();
    const snippet = `![${alt}](${image.url})`;
    const current = this.bodyCtrl.value ?? '';
    const next = current.trim().length === 0 ? snippet : `${current.replace(/\s*$/, '')}\n\n${snippet}\n`;
    this.bodyCtrl.setValue(next);
    this.bodyCtrl.markAsDirty();
    this.imagePanelOpen.set(false);
  }

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    // La preview suit la valeur du textarea (gate navigateur géré par le service).
    this.bodyCtrl.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((value) => {
        this.bodyPreview.set(this.markdown.render(value));
      });

    const slug = this.route.snapshot.paramMap.get('slug');

    try {
      await this.loadCategories();

      if (slug) {
        await this.loadForEdit(slug);
      } else {
        // Création : type par défaut question ; tutorial réservé aux modders.
        this.type.set('question');
        // Langue de contenu pré-remplie avec la langue de l'utilisateur (spec §6.5).
        this.contentLanguageCtrl.setValue(this.language.current() || DEFAULT_LANGUAGE);
        // Pont « discuter ce cours » : titre pré-rempli depuis le mini-cours.
        const prefillTitle = this.route.snapshot.queryParamMap.get('title');
        if (prefillTitle) {
          this.titleCtrl.setValue(prefillTitle.slice(0, TITLE_MAX));
        }
      }

      this.bodyPreview.set(this.markdown.render(this.bodyCtrl.value));
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  private async loadCategories(): Promise<void> {
    try {
      const categories = await firstValueFrom(this.categoryService.list());
      this.categories.set(categories);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.error.loadCategories'));
    }
  }

  private async loadForEdit(slug: string): Promise<void> {
    try {
      const topic = await firstValueFrom(this.topicService.getBySlug(slug));
      this.applyTopic(topic);
      this.isEdit.set(true);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.editor.notFound'));
      await this.router.navigate(['/', this.language.current(), 'forum']);
    }
  }

  private applyTopic(topic: TopicDetail): void {
    this.editTopicId = topic.id;
    this.editSlug = topic.slug;
    this.editTopicSlug.set(topic.slug);
    this.translations.set(topic.translations ?? []);
    this.type.set(topic.type); // non modifiable en édition (lecture seule UI)

    this.form.patchValue({
      title: topic.title,
      categoryId: this.resolveCategoryId(topic),
      bodyMarkdown: topic.bodyMarkdown,
      contentLanguage: topic.language,
    });

    this.tags.set([...topic.tags]);

    this.snippets.clear();
    for (const s of topic.snippets) {
      this.snippets.push(this.buildSnippet({
        title: s.title ?? '',
        fileName: s.fileName ?? '',
        language: s.language,
        code: s.code,
        order: s.order,
      }));
    }
  }

  /** Le DTO renvoie slug et nom de catégorie ; on le remappe vers l'id pour le select. */
  private resolveCategoryId(topic: Pick<TopicDetail, 'categoryName' | 'categorySlug'>): number | null {
    const match = topic.categorySlug
      ? this.categories().find((c) => c.slug === topic.categorySlug)
      : this.categories().find((c) => c.name === topic.categoryName);
    return match?.id ?? null;
  }

  // --- Traductions liées (MODDER+ / auteur, édition uniquement) ---

  public nativeName(language: string): string {
    return NATIVE_NAMES[language] ?? language;
  }

  public toggleLinkPanel(): void {
    this.linkPanelOpen.update((v) => !v);
  }

  public onLinkTargetInput(event: Event): void {
    this.linkTargetSlug.set((event.target as HTMLInputElement).value);
  }

  /** Rattache ce topic au groupe de traductions du topic cible. */
  public async linkTranslation(): Promise<void> {
    const target = this.linkTargetSlug().trim();
    if (this.editTopicId == null || !target || this.linking()) return;

    this.linking.set(true);
    try {
      await firstValueFrom(this.topicService.linkTranslation(this.editTopicId, target));
      this.toaster.success(this.translate.instant('tutorial.translations.linkSuccess'));
      this.linkTargetSlug.set('');
      this.linkPanelOpen.set(false);
      if (this.editSlug) await this.loadForEdit(this.editSlug);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.translations.linkError'));
    } finally {
      this.linking.set(false);
      this.cdr.markForCheck();
    }
  }

  // --- Type (création uniquement) ---

  public selectType(type: TopicType): void {
    if (this.isEdit()) return;
    if (type === 'tutorial' && !this.isModdeur()) return;
    this.type.set(type);
  }

  public typeLabel(type: TopicType): string {
    return this.translate.instant(type === 'tutorial' ? 'forum.types.tutorial' : 'forum.types.question');
  }

  // --- Tags ---

  public addTagFromInput(): void {
    const raw = this.tagInput;
    this.tagInput = '';

    const candidates = raw
      .split(',')
      .map((t) => t.trim().toLowerCase())
      .filter((t) => t.length > 0);

    if (candidates.length === 0) return;

    this.tags.update((current) => {
      const next = [...current];
      for (const tag of candidates) {
        if (next.length >= MAX_TAGS) break;
        if (!next.includes(tag)) next.push(tag);
      }
      return next;
    });
  }

  public onTagKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' || event.key === ',') {
      event.preventDefault();
      this.addTagFromInput();
      return;
    }
    if (event.key === 'Backspace' && this.tagInput.length === 0 && this.tags().length > 0) {
      this.tags.update((current) => current.slice(0, -1));
    }
  }

  public removeTag(tag: string): void {
    this.tags.update((current) => current.filter((t) => t !== tag));
  }

  public get tagsFull(): boolean {
    return this.tags().length >= MAX_TAGS;
  }

  // --- Snippets ---

  private buildSnippet(value?: Partial<CodeSnippetInput>): FormGroup {
    return this.fb.group({
      title: this.fb.control(value?.title ?? '', { nonNullable: true }),
      fileName: this.fb.control(value?.fileName ?? '', { nonNullable: true }),
      language: this.fb.control(value?.language ?? 'csharp', {
        nonNullable: true,
        validators: [Validators.required],
      }),
      code: this.fb.control(value?.code ?? '', {
        nonNullable: true,
        validators: [Validators.required],
      }),
      order: this.fb.control<number | null>(value?.order ?? null),
    });
  }

  public addSnippet(): void {
    if (this.snippets.length >= MAX_SNIPPETS) return;
    this.snippets.push(this.buildSnippet({ order: this.snippets.length }));
  }

  public removeSnippet(index: number): void {
    this.snippets.removeAt(index);
  }

  public get snippetsFull(): boolean {
    return this.snippets.length >= MAX_SNIPPETS;
  }

  // --- Soumission ---

  public get canSubmit(): boolean {
    return this.form.valid && !this.submitting() && !this.loading();
  }

  public async submit(): Promise<void> {
    if (!this.form.valid) {
      this.form.markAllAsTouched();
      this.toaster.error(this.translate.instant('forum.editor.formInvalid'));
      return;
    }

    this.submitting.set(true);

    try {
      if (this.isEdit()) {
        await this.submitUpdate();
      } else {
        await this.submitCreate();
      }
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.editor.genericError'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  private async submitCreate(): Promise<void> {
    const req: CreateTopicRequest = {
      title: this.titleCtrl.value.trim(),
      type: this.type(),
      bodyMarkdown: this.bodyCtrl.value,
      categoryId: this.form.value.categoryId ?? undefined,
      tags: this.tags().length > 0 ? this.tags() : undefined,
      snippets: this.collectSnippets(),
      publish: this.form.value.publish === true,
      language: this.contentLanguageCtrl.value,
    };

    const result = await firstValueFrom(this.topicService.create(req));
    const slug = result?.data;

    this.toaster.success(result?.message ?? this.translate.instant('forum.editor.created'));

    const lang = this.language.current();
    if (!slug) {
      await this.router.navigate(['/', lang, 'forum']);
      return;
    }

    // Brouillon : rester dans l'éditeur pour continuer à travailler.
    // Publication : aller à la page publique du sujet.
    await this.router.navigate(req.publish ? ['/', lang, 'forum', slug] : ['/', lang, 'forum', slug, 'edit']);
  }

  private async submitUpdate(): Promise<void> {
    if (this.editTopicId === null) return;

    const req: UpdateTopicRequest = {
      title: this.titleCtrl.value.trim(),
      bodyMarkdown: this.bodyCtrl.value,
      categoryId: this.form.value.categoryId ?? undefined,
      tags: this.tags(),
      snippets: this.collectSnippets(),
      language: this.contentLanguageCtrl.value,
    };

    const result = await firstValueFrom(this.topicService.update(this.editTopicId, req));
    this.toaster.success(result?.message ?? this.translate.instant('forum.editor.updated'));

    await this.router.navigate(['/', this.language.current(), 'forum', this.editSlug]);
  }

  private collectSnippets(): CodeSnippetInput[] | undefined {
    const raw = this.snippets.controls;
    if (raw.length === 0) return undefined;

    return raw.map((group, index) => {
      const value = group.value as {
        title?: string;
        fileName?: string;
        language: string;
        code: string;
        order?: number | null;
      };

      const snippet: CodeSnippetInput = {
        language: value.language,
        code: value.code,
        order: value.order ?? index,
      };

      const title = value.title?.trim();
      const fileName = value.fileName?.trim();
      if (title) snippet.title = title;
      if (fileName) snippet.fileName = fileName;

      return snippet;
    });
  }

  public cancel(): void {
    const lang = this.language.current();
    if (this.isEdit() && this.editSlug) {
      void this.router.navigate(['/', lang, 'forum', this.editSlug]);
    } else {
      void this.router.navigate(['/', lang, 'forum']);
    }
  }
}
