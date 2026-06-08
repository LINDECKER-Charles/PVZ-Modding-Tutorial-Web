import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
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
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownEditorComponent } from '../../shared/markdown-editor/markdown-editor';
import {
  ContentStatus,
  CreateLessonRequest,
  LessonDetail,
  UpdateLessonRequest,
} from '../../../models/tutorial/tutorial.model';

const TITLE_MIN = 3;
const TITLE_MAX = 160;
const SUMMARY_MAX = 300;
const BODY_MAX = 80_000;

@Component({
  selector: 'app-tutorial-lesson-editor',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, MarkdownEditorComponent, TranslateModule],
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
  public readonly BODY_MAX = BODY_MAX;
  protected readonly statuses: readonly { value: ContentStatus; labelKey: string }[] = [
    { value: 'draft', labelKey: 'tutorial.lessonEditor.statusDraft' },
    { value: 'published', labelKey: 'tutorial.lessonEditor.statusPublished' },
    { value: 'archived', labelKey: 'tutorial.lessonEditor.statusArchived' },
  ];

  protected readonly loading = signal<boolean>(false);
  protected readonly submitting = signal<boolean>(false);
  protected readonly isEdit = signal<boolean>(false);

  private editId: number | null = null;
  private moduleId: number | null = null;
  private editSlug: string | null = null;

  protected readonly form: FormGroup = this.fb.group({
    title: this.fb.control('', {
      nonNullable: true,
      validators: [Validators.required, Validators.minLength(TITLE_MIN), Validators.maxLength(TITLE_MAX)],
    }),
    summary: this.fb.control('', { nonNullable: true, validators: [Validators.maxLength(SUMMARY_MAX)] }),
    bodyMarkdown: this.fb.control('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(BODY_MAX)],
    }),
    publish: this.fb.control(false, { nonNullable: true }),
    status: this.fb.control<ContentStatus>('draft', { nonNullable: true }),
  });

  public get titleCtrl(): FormControl<string> {
    return this.form.get('title') as FormControl<string>;
  }

  public get bodyCtrl(): FormControl<string> {
    return this.form.get('bodyMarkdown') as FormControl<string>;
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
    }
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
    this.form.patchValue({
      title: lesson.title,
      summary: lesson.summary ?? '',
      bodyMarkdown: lesson.bodyMarkdown,
      status: lesson.status,
    });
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
        const req: UpdateLessonRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          bodyMarkdown: raw.bodyMarkdown,
          status: raw.status,
        };
        await firstValueFrom(this.lessonService.update(this.editId, req));
        this.toaster.success(this.translate.instant('tutorial.lessonEditor.updated'));
        await this.router.navigate(['/tutorial/lecon', this.editSlug]);
      } else if (this.moduleId != null) {
        const req: CreateLessonRequest = {
          title: raw.title.trim(),
          summary: raw.summary.trim() || undefined,
          bodyMarkdown: raw.bodyMarkdown,
          publish: raw.publish,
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
}
