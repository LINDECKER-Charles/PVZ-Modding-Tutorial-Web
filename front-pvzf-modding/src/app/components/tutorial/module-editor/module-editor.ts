import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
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
import { firstValueFrom } from 'rxjs';
import { startWith } from 'rxjs/operators';
import { toSignal } from '@angular/core/rxjs-interop';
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
import { NATIVE_NAMES } from '../../../models/i18n/i18n.model';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { PageHeadComponent } from '../../shared/page-head/page-head';
import { TranslationSourceModalComponent } from '../translation-source-modal/translation-source-modal';
import { LocLinkPipe, localizeCommands } from '../../../pipes/loc-link.pipe';
import { LanguageService } from '../../../services/core/language';
import { apiErrorBody, apiErrorMessage, apiErrorStatus } from '../../../core/api-error';

const TITLE_MIN = 3;
const TITLE_MAX = 150;
const SUMMARY_MAX = 500;

@Component({
  selector: 'app-tutorial-module-editor',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    TranslateModule,
    CheckboxComponent,
    PageHeadComponent,
    TranslationSourceModalComponent,
    LocLinkPipe,
  ],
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

  /** Traductions du module en cours d'édition (vues frères du groupe, lecture seule). */
  protected readonly translations = signal<ContentTranslation[]>([]);

  /** Export du module : état de téléchargement + inclusion des traductions. */
  protected readonly exporting = signal<boolean>(false);
  protected readonly exportWithTranslations = signal<boolean>(false);

  // ===== Feature 37 : création d'un module comme traduction par copie liée =====
  /** L'utilisateur déclare que ce nouveau module est la traduction d'un module existant. */
  protected readonly isTranslation = signal<boolean>(false);
  /** Visibilité du sélecteur (modal) de module source. */
  protected readonly sourceModalOpen = signal<boolean>(false);
  /** Module source choisi dans le modal (la copie en hérite tout le contenu). */
  protected readonly translationSource = signal<ModuleTranslationCandidate | null>(null);

  private editId: number | null = null;
  protected readonly moduleLanguageSig = signal<string | null>(null);

  /** Nom natif de la langue du module courant (rappel dans le panneau traductions). */
  protected readonly currentLanguageName = computed<string>(() => {
    const code = this.moduleLanguageSig();
    return code ? (NATIVE_NAMES[code] ?? code) : '';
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

  private get languageCtrl(): FormControl<string> {
    return this.form.get('language') as FormControl<string>;
  }

  /** Langue cible courante du formulaire (réactive) — amorce le modal de sélection de source. */
  private readonly languageSig = toSignal(
    this.languageCtrl.valueChanges.pipe(startWith(this.languageCtrl.value)),
    { initialValue: this.languageCtrl.value },
  );
  protected readonly targetLanguage = computed<string>(() => this.languageSig() || 'fr');
  protected readonly targetLanguageName = computed<string>(() => {
    const code = this.targetLanguage();
    return NATIVE_NAMES[code] ?? code;
  });

  /** Nom natif de la langue source sélectionnée (preview dans le formulaire). */
  protected readonly sourceLanguageName = computed<string>(() => {
    const src = this.translationSource();
    return src ? (NATIVE_NAMES[src.language] ?? src.language) : '';
  });

  async ngOnInit(): Promise<void> {
    const slug = this.route.snapshot.paramMap.get('slug');
    if (!slug) return; // mode création

    this.isEdit.set(true);
    this.loading.set(true);
    try {
      const module = await firstValueFrom(this.moduleService.getBySlug(slug, true));
      this.fillForm(module);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.moduleEditor.errorNotFound'));
      await this.router.navigate(['/', this.language.current(), 'tutorial']);
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  private fillForm(module: ModuleDetail): void {
    this.editId = module.id;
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

  // ===== Feature 37 : création comme traduction par copie liée =====

  /** Bascule la case « traduction d'un module existant » ; ouvre/ferme le sélecteur. */
  protected onIsTranslationChange(checked: boolean): void {
    this.isTranslation.set(checked);
    if (checked) {
      this.sourceModalOpen.set(true);
    } else {
      this.sourceModalOpen.set(false);
      this.translationSource.set(null);
    }
  }

  /** Ré-ouvre le sélecteur pour changer de module source. */
  protected openSourceModal(): void {
    this.sourceModalOpen.set(true);
  }

  /** Source choisie dans le modal : on la mémorise et on ferme. */
  protected onSourceSelected(candidate: ModuleTranslationCandidate): void {
    this.translationSource.set(candidate);
    this.sourceModalOpen.set(false);
  }

  /** Annulation du modal : si aucune source n'est encore choisie, on décoche. */
  protected onSourceCancel(): void {
    this.sourceModalOpen.set(false);
    if (!this.translationSource()) {
      this.isTranslation.set(false);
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
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.transfer.errorGeneric'));
    } finally {
      this.exporting.set(false);
      this.cdr.markForCheck();
    }
  }

  protected async submit(): Promise<void> {
    if (this.submitting()) return;

    // Création par copie liée : le contenu (titre, leçons…) provient de la source ;
    // seuls la source choisie et la langue cible importent.
    if (!this.isEdit() && this.isTranslation()) {
      await this.submitTranslation();
      return;
    }

    if (this.form.invalid) {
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
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.moduleEditor.errorGeneric'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  /**
   * Soumet une traduction par copie liée : clone le module source dans la langue cible
   * (Draft forcé serveur), puis redirige vers l'édition du nouveau module (slug renvoyé).
   */
  private async submitTranslation(): Promise<void> {
    const source = this.translationSource();
    if (!source) {
      // Source obligatoire : ré-ouvre le sélecteur plutôt que d'échouer silencieusement.
      this.toaster.error(this.translate.instant('tutorial.translationModal.errorNoSource'));
      this.sourceModalOpen.set(true);
      return;
    }

    const targetLanguage = this.targetLanguage();
    this.submitting.set(true);
    try {
      const res = await firstValueFrom(this.moduleService.translateModule(source.id, targetLanguage));
      const slug = res.data;
      if (!slug) {
        this.toaster.error(res.message || this.translate.instant('tutorial.translations.createError'));
        return;
      }
      this.toaster.success(this.translate.instant('tutorial.translations.createSuccess'));
      await this.router.navigate(
        localizeCommands(['/tutorial/module', slug, 'edit'], this.language.current()) as unknown[],
      );
    } catch (error) {
      console.error(error);
      this.toaster.error(this.mapTranslateError(error));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  /**
   * Mappe une erreur de `translateModule` sur un message i18n explicite.
   * Le backend renvoie un ProblemDetails ; on s'appuie sur le code d'erreur (`error.code`)
   * quand il est fourni, sinon sur le statut HTTP, sinon sur le `message`/`detail` serveur.
   */
  private mapTranslateError(error: unknown): string {
    const payload = apiErrorBody(error) ?? {};
    const code: string | undefined = payload.code ?? payload.errorCode;
    const status: number | undefined = apiErrorStatus(error);

    if (code === 'translation_language_exists' || status === 409) {
      return this.translate.instant('tutorial.translations.errorAlreadyTranslated');
    }
    if (code === 'translation_same_language') {
      return this.translate.instant('tutorial.translations.errorSameLanguage');
    }
    if (code === 'module_not_found' || status === 404) {
      return this.translate.instant('tutorial.translations.errorNotFound');
    }
    return payload.message ?? payload.detail ?? this.translate.instant('tutorial.translations.createError');
  }

  protected async remove(): Promise<void> {
    if (this.editId == null || !this.auth.isAdminSignal()) return;
    this.submitting.set(true);
    try {
      await firstValueFrom(this.moduleService.delete(this.editId));
      this.toaster.success(this.translate.instant('tutorial.moduleEditor.deleted'));
      await this.router.navigate(['/', this.language.current(), 'tutorial']);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.moduleEditor.errorDelete'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }
}
