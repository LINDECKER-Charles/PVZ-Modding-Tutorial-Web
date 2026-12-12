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
  CreateModuleRequest,
  ModuleDetail,
  TUTORIAL_LANGUAGES,
  UpdateModuleRequest,
} from '../../../models/tutorial/tutorial.model';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { SelectComponent } from '../../shared/select/select.component';
import { SelectOption } from '../../shared/select/select.model';
import { PageHeadComponent } from '../../shared/page-head/page-head';
import { LocLinkPipe, localizeCommands } from '../../../pipes/loc-link.pipe';
import { LanguageService } from '../../../services/core/language';
import { apiErrorMessage } from '../../../core/api-error';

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
    LocLinkPipe,
    SelectComponent,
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
  /** Langues de contenu (noms natifs balisés `lang`, filtrables par code). */
  protected readonly languageOptions: readonly SelectOption<string>[] = TUTORIAL_LANGUAGES.map(
    ({ value, label }) => ({ value, label, lang: value, keywords: value }),
  );
  protected readonly statuses: readonly { value: ContentStatus; labelKey: string }[] = [
    { value: 'draft', labelKey: 'tutorial.moduleEditor.statusDraft' },
    { value: 'published', labelKey: 'tutorial.moduleEditor.statusPublished' },
    { value: 'archived', labelKey: 'tutorial.moduleEditor.statusArchived' },
  ];

  protected readonly loading = signal<boolean>(false);
  protected readonly submitting = signal<boolean>(false);
  protected readonly isEdit = signal<boolean>(false);

  /** Export du module : état de téléchargement. */
  protected readonly exporting = signal<boolean>(false);

  private editId: number | null = null;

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
    this.form.patchValue({
      title: module.title,
      summary: module.summary ?? '',
      language: module.language,
      status: module.status,
    });
    // La langue reste éditable en édition (1 module = 1 langue ; le back ré-aligne les leçons).
  }

  /** Télécharge l'archive zip du module (MODDER+). */
  protected async exportModule(): Promise<void> {
    if (this.editId == null || !this.auth.isModdeurSignal() || this.exporting()) return;

    this.exporting.set(true);
    try {
      await firstValueFrom(this.transferService.exportModule(this.editId));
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
          language: raw.language,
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
