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
import {
  FormBuilder,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subject, firstValueFrom } from 'rxjs';
import { debounceTime, distinctUntilChanged, startWith, switchMap } from 'rxjs/operators';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { ModuleService } from '../../../services/request/tutorial/module.service';
import { ModuleTransferService } from '../../../services/request/tutorial/module-transfer.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import {
  ContentStatus,
  ContentTranslation,
  CreateModuleRequest,
  ModuleDetail,
  ModuleTranslationCandidate,
  TUTORIAL_LANGUAGES,
  UpdateModuleRequest,
} from '../../../models/tutorial/tutorial.model';
import { NATIVE_NAMES, SUPPORTED_LANGUAGES } from '../../../models/i18n/i18n.model';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { PageHeadComponent } from '../../shared/page-head/page-head';
import { LocLinkPipe, localizeCommands } from '../../../pipes/loc-link.pipe';
import { LanguageService } from '../../../services/core/language';

const TITLE_MIN = 3;
const TITLE_MAX = 150;
const SUMMARY_MAX = 500;

@Component({
  selector: 'app-tutorial-module-editor',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, TranslateModule, CheckboxComponent, PageHeadComponent, LocLinkPipe],
  templateUrl: './module-editor.html',
  styleUrl: './module-editor.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModuleEditorComponent implements OnInit {

  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);
  private readonly moduleService = inject(ModuleService);
  private readonly transferService = inject(ModuleTransferService);
  protected readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public readonly TITLE_MIN = TITLE_MIN;
  public readonly TITLE_MAX = TITLE_MAX;
  public readonly SUMMARY_MAX = SUMMARY_MAX;
  protected readonly languages = TUTORIAL_LANGUAGES;
  protected readonly statuses: readonly { value: ContentStatus; labelKey: string }[] = [
    { value: 'draft', labelKey: 'tutorial.moduleEditor.statusDraft' },
    { value: 'published', labelKey: 'tutorial.moduleEditor.statusPublished' },
    { value: 'archived', labelKey: 'tutorial.moduleEditor.statusArchived' },
  ];

  protected readonly loading = signal<boolean>(false);
  protected readonly submitting = signal<boolean>(false);
  protected readonly isEdit = signal<boolean>(false);

  /** Traductions du module en cours d'édition (vues frères du groupe). */
  protected readonly translations = signal<ContentTranslation[]>([]);
  protected readonly creatingTranslation = signal<boolean>(false);
  protected readonly linking = signal<boolean>(false);

  /** Erreur inline du panneau traductions (création/lien) — affichée sous le champ concerné. */
  protected readonly translationError = signal<string>('');

  // ===== FIX-5 : autocomplete de liaison par recherche (jamais de slug saisi) =====
  /** Langue cible de la recherche de modules candidats à lier. */
  protected readonly linkSearchLang = signal<string>('');
  protected readonly linkSearchTerm = signal<string>('');
  protected readonly linkSearchResults = signal<ModuleTranslationCandidate[]>([]);
  protected readonly linkSearchLoading = signal<boolean>(false);
  protected readonly linkSearched = signal<boolean>(false);
  private readonly linkSearch$ = new Subject<string>();

  /** Export du module : état de téléchargement + inclusion des traductions. */
  protected readonly exporting = signal<boolean>(false);
  protected readonly exportWithTranslations = signal<boolean>(false);
  /** Langue cible sélectionnée pour amorcer une nouvelle traduction. */
  protected readonly newTranslationLang = signal<string>('');

  private editId: number | null = null;
  private moduleSlug: string | null = null;
  protected readonly moduleLanguageSig = signal<string | null>(null);

  /** Nom natif de la langue du module courant (rappel dans le panneau traductions). */
  protected readonly currentLanguageName = computed<string>(() => {
    const code = this.moduleLanguageSig();
    return code ? (NATIVE_NAMES[code] ?? code) : '';
  });

  constructor() {
    // Recherche de modules candidats à lier : debounce + dernière requête gagnante.
    this.linkSearch$
      .pipe(
        debounceTime(300),
        distinctUntilChanged(),
        switchMap((term) => {
          const lang = this.linkSearchLang();
          if (this.editId == null || !lang || term.trim().length < 2) {
            this.linkSearchLoading.set(false);
            return [];
          }
          this.linkSearchLoading.set(true);
          return this.moduleService.searchModulesForTranslation(this.editId, lang, term);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (results) => {
          this.linkSearchResults.set(results);
          this.linkSearchLoading.set(false);
          this.linkSearched.set(true);
          this.cdr.markForCheck();
        },
        error: () => {
          this.linkSearchResults.set([]);
          this.linkSearchLoading.set(false);
          this.linkSearched.set(true);
          this.cdr.markForCheck();
        },
      });
  }

  /** Langues encore disponibles pour une traduction (supportées, hors langue courante et déjà présentes). */
  protected readonly availableTranslationLanguages = computed<{ code: string; name: string }[]>(() => {
    const lang = this.moduleLanguageSig();
    const taken = new Set<string>([
      ...(lang ? [lang] : []),
      ...this.translations().map((t) => t.language),
    ]);
    return SUPPORTED_LANGUAGES
      .filter((code) => !taken.has(code))
      .map((code) => ({ code, name: NATIVE_NAMES[code] ?? code }));
  });

  protected nativeName(code: string): string {
    return NATIVE_NAMES[code] ?? code;
  }

  protected readonly form: FormGroup = this.fb.group({
    title: this.fb.control('', {
      nonNullable: true,
      validators: [Validators.required, Validators.minLength(TITLE_MIN), Validators.maxLength(TITLE_MAX)],
    }),
    summary: this.fb.control('', { nonNullable: true, validators: [Validators.maxLength(SUMMARY_MAX)] }),
    language: this.fb.control('fr', { nonNullable: true }),
    publish: this.fb.control(false, { nonNullable: true }),
    status: this.fb.control<ContentStatus>('draft', { nonNullable: true }),
  });

  public get titleCtrl(): FormControl<string> {
    return this.form.get('title') as FormControl<string>;
  }

  public get statusCtrl(): FormControl<ContentStatus> {
    return this.form.get('status') as FormControl<ContentStatus>;
  }

  private get publishCtrl(): FormControl<boolean> {
    return this.form.get('publish') as FormControl<boolean>;
  }

  /** Statut courant réactif (signal-first) pour piloter le badge hero + le segment. */
  private readonly statusSig = toSignal(
    this.statusCtrl.valueChanges.pipe(startWith(this.statusCtrl.value)),
    { initialValue: this.statusCtrl.value },
  );

  /** Intention de publication (mode création) réactive pour le badge hero. */
  private readonly publishSig = toSignal(
    this.publishCtrl.valueChanges.pipe(startWith(this.publishCtrl.value)),
    { initialValue: this.publishCtrl.value },
  );

  /** Le module est-il « publié » du point de vue de l'utilisateur (édition) ou le sera-t-il (création) ? */
  protected readonly isPublished = computed<boolean>(() =>
    this.isEdit() ? this.statusSig() === 'published' : this.publishSig(),
  );

  async ngOnInit(): Promise<void> {
    const slug = this.route.snapshot.paramMap.get('slug');
    if (!slug) return; // mode création

    this.isEdit.set(true);
    this.loading.set(true);
    try {
      const module = await firstValueFrom(this.moduleService.getBySlug(slug, true));
      this.fillForm(module);
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.moduleEditor.errorNotFound'));
      await this.router.navigate(['/', this.language.current(), 'tutorial']);
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  private fillForm(module: ModuleDetail): void {
    this.editId = module.id;
    this.moduleSlug = module.slug;
    this.moduleLanguageSig.set(module.language);
    this.translations.set(module.translations ?? []);
    this.form.patchValue({
      title: module.title,
      summary: module.summary ?? '',
      language: module.language,
      status: module.status,
    });
    this.form.get('language')?.disable(); // langue figée après création
  }

  /**
   * Amorce un brouillon de traduction dans la langue sélectionnée puis ouvre son éditeur.
   * Le contenu profond (leçons) n'est pas cloné — il est rédigé/relié ensuite.
   */
  protected async addTranslation(): Promise<void> {
    const lang = this.newTranslationLang();
    if (this.editId == null || !lang || this.creatingTranslation()) return;

    this.creatingTranslation.set(true);
    this.translationError.set('');
    try {
      // Un 400 part dans le catch (pas de branche `res.success` morte ici).
      const res = await firstValueFrom(this.moduleService.createTranslation(this.editId, lang));
      if (!res.data?.slug) {
        this.translationError.set(res.message || this.translate.instant('tutorial.translations.createError'));
        return;
      }
      this.toaster.success(this.translate.instant('tutorial.translations.createSuccess'));
      await this.router.navigate(['/', this.language.current(), 'tutorial', 'module', res.data.slug, 'edit']);
    } catch (error: any) {
      console.error(error);
      const message = error?.error?.message ?? this.translate.instant('tutorial.translations.createError');
      this.translationError.set(message);
      this.toaster.error(message);
    } finally {
      this.creatingTranslation.set(false);
      this.cdr.markForCheck();
    }
  }

  // ===== FIX-5 : recherche + liaison par autocomplete (jamais de slug saisi) =====

  /** Sélectionne la langue cible de la recherche puis relance la recherche courante. */
  protected onLinkSearchLangChange(lang: string): void {
    this.linkSearchLang.set(lang);
    this.linkSearchResults.set([]);
    this.linkSearched.set(false);
    if (this.linkSearchTerm().trim().length >= 2) {
      this.linkSearch$.next(this.linkSearchTerm());
    }
  }

  /** Met à jour le terme de recherche et déclenche le pipeline (debounce). */
  protected onLinkSearchTermChange(term: string): void {
    this.linkSearchTerm.set(term);
    this.translationError.set('');
    if (!this.linkSearchLang() || term.trim().length < 2) {
      this.linkSearchResults.set([]);
      this.linkSearched.set(false);
      this.linkSearchLoading.set(false);
      return;
    }
    this.linkSearch$.next(term);
  }

  /** Rattache un module candidat (choisi dans l'autocomplete) au groupe de traductions. */
  protected async linkCandidate(candidate: ModuleTranslationCandidate): Promise<void> {
    if (this.editId == null || this.linking()) return;

    this.linking.set(true);
    this.translationError.set('');
    try {
      await firstValueFrom(this.moduleService.linkTranslation(this.editId, candidate.slug));
      this.toaster.success(this.translate.instant('tutorial.translations.linkSuccess'));
      if (this.moduleSlug) {
        this.translations.set(await firstValueFrom(this.moduleService.listTranslations(this.moduleSlug)));
      }
      // Réinitialise la recherche après une liaison réussie.
      this.linkSearchTerm.set('');
      this.linkSearchResults.set([]);
      this.linkSearched.set(false);
    } catch (error: any) {
      console.error(error);
      const message = error?.error?.message ?? this.translate.instant('tutorial.translations.linkError');
      this.translationError.set(message);
      this.toaster.error(message);
    } finally {
      this.linking.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Télécharge l'archive zip du module (MODDER+), traductions incluses si coché. */
  protected async exportModule(): Promise<void> {
    if (this.editId == null || !this.auth.isModdeurSignal() || this.exporting()) return;

    this.exporting.set(true);
    try {
      await firstValueFrom(
        this.transferService.exportModule(this.editId, this.exportWithTranslations()),
      );
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.transfer.errorGeneric'));
    } finally {
      this.exporting.set(false);
      this.cdr.markForCheck();
    }
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    const raw = this.form.getRawValue();

    try {
      if (this.isEdit() && this.editId != null) {
        const req: UpdateModuleRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          status: raw.status,
        };
        await firstValueFrom(this.moduleService.update(this.editId, req));
        this.toaster.success(this.translate.instant('tutorial.moduleEditor.updated'));
        await this.router.navigate(['/', this.language.current(), 'tutorial']);
      } else {
        const req: CreateModuleRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          language: raw.language,
          publish: raw.publish,
        };
        const res = await firstValueFrom(this.moduleService.create(req));
        const slug = res.data;
        if (!slug) {
          // Cas anormal : succès HTTP sans slug exploitable -> on reste sur l'éditeur.
          this.toaster.error(res.message || this.translate.instant('tutorial.moduleEditor.errorGeneric'));
          return;
        }
        this.toaster.success(this.translate.instant('tutorial.moduleEditor.created'));
        await this.router.navigate(
          localizeCommands(['/tutorial/module', slug], this.language.current()) as unknown[],
        );
      }
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.moduleEditor.errorGeneric'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  protected async remove(): Promise<void> {
    if (this.editId == null || !this.auth.isAdminSignal()) return;
    this.submitting.set(true);
    try {
      await firstValueFrom(this.moduleService.delete(this.editId));
      this.toaster.success(this.translate.instant('tutorial.moduleEditor.deleted'));
      await this.router.navigate(['/', this.language.current(), 'tutorial']);
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.moduleEditor.errorDelete'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }
}
