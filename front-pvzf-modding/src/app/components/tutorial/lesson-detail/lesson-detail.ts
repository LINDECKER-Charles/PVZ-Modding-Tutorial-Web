import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { LessonDetail, UserPreview } from '../../../models/tutorial/tutorial.model';

@Component({
  selector: 'app-tutorial-lesson-detail',
  standalone: true,
  imports: [RouterLink, DatePipe, TranslateModule],
  templateUrl: './lesson-detail.html',
  styleUrl: './lesson-detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LessonDetailComponent implements OnInit {

  protected readonly md = inject(MarkdownService);
  protected readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly lessonService = inject(LessonService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);

  protected readonly lesson = signal<LessonDetail | null>(null);
  protected readonly loading = signal<boolean>(true);
  protected readonly notFound = signal<boolean>(false);
  protected readonly mutating = signal<boolean>(false);

  protected readonly isModder = computed(() => this.auth.isModderSignal());
  protected readonly isAdmin = computed(() => this.auth.isAdminSignal());

  protected readonly bodyHtml = computed(() => {
    const l = this.lesson();
    return l ? this.md.render(l.bodyMarkdown) : '';
  });

  protected readonly canPublish = computed(() => this.isModder() && this.lesson()?.status !== 'published');

  async ngOnInit(): Promise<void> {
    // Recharge sur changement de slug (navigation précédent/suivant sans démontage).
    this.route.paramMap.subscribe((params) => {
      const slug = params.get('slug') ?? '';
      void this.load(slug);
    });
  }

  private async load(slug: string): Promise<void> {
    this.loading.set(true);
    this.notFound.set(false);

    try {
      // Le back n'autorise includeDrafts qu'aux MODDER+ ; sinon il est ignoré.
      const lesson = await firstValueFrom(this.lessonService.getBySlug(slug, this.isModder()));
      this.lesson.set(lesson);
    } catch (error: any) {
      console.error(error);
      if (error?.status === 404) {
        this.notFound.set(true);
      } else {
        this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.lesson.errorLoad'));
      }
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  protected displayName(author?: UserPreview | null): string {
    if (!author) return this.translate.instant('tutorial.lesson.unknownAuthor');
    return author.username?.trim() || author.slug;
  }

  protected async publish(): Promise<void> {
    const l = this.lesson();
    if (!l) return;
    await this.run(
      () => this.lessonService.update(l.id, { status: 'published' }),
      this.translate.instant('tutorial.lesson.published'),
      () => this.load(l.slug),
    );
  }

  protected async remove(): Promise<void> {
    const l = this.lesson();
    if (!l) return;
    await this.run(
      () => this.lessonService.delete(l.id),
      this.translate.instant('tutorial.lesson.deleted'),
      async () => {
        await this.router.navigate(['/tutorial']);
      },
    );
  }

  private async run(
    action: () => ReturnType<LessonService['update']>,
    successMessage: string,
    onSuccess: () => void | Promise<void>,
  ): Promise<void> {
    this.mutating.set(true);
    try {
      await firstValueFrom(action());
      this.toaster.success(successMessage);
      await onSuccess();
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.lesson.errorGeneric'));
    } finally {
      this.mutating.set(false);
      this.cdr.markForCheck();
    }
  }
}
