import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  ElementRef,
  EventEmitter,
  Input,
  OnDestroy,
  Output,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { BlockRendererComponent } from '../../shared/block-renderer/block-renderer';
import { IconComponent } from '../../shared/icon/icon.component';
import { RoleBadgeComponent } from '../../shared/role-badge/role-badge.component';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { apiErrorMessage } from '../../../core/api-error';
import {
  LessonVersionDetail,
  LessonVersionSummary,
  UserPreview,
} from '../../../models/tutorial/tutorial.model';

/**
 * Panneau d'historique de versions d'une leçon (MODDER+), affiché en dialogue
 * modal accessible (focus trap, ESC). Liste les versions (numéro, éditeur, date),
 * permet d'ouvrir un instantané en lecture seule (block-renderer) et de restaurer.
 * N'a de sens qu'en édition d'une leçon existante (`lessonId` requis).
 */
@Component({
  selector: 'app-lesson-version-history',
  standalone: true,
  imports: [DatePipe, TranslateModule, BlockRendererComponent, RoleBadgeComponent, IconComponent, PvzfSpriteComponent],
  templateUrl: './lesson-version-history.html',
  styleUrl: './lesson-version-history.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LessonVersionHistoryComponent implements OnDestroy {

  private readonly lessonService = inject(LessonService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly cdr = inject(ChangeDetectorRef);

  @Input({ required: true }) lessonId!: number;
  /** Émis après une restauration réussie : l'éditeur recharge son état. */
  @Output() readonly restored = new EventEmitter<void>();

  private readonly dialogRef = viewChild<ElementRef<HTMLElement>>('dialog');

  protected readonly open = signal<boolean>(false);
  protected readonly loading = signal<boolean>(false);
  protected readonly versions = signal<LessonVersionSummary[]>([]);
  protected readonly selected = signal<LessonVersionDetail | null>(null);
  protected readonly viewLoading = signal<boolean>(false);
  protected readonly restoring = signal<boolean>(false);

  protected readonly hasVersions = computed(() => this.versions().length > 0);

  /** Élément à re-focaliser à la fermeture (déclencheur). */
  private trigger: HTMLElement | null = null;

  ngOnDestroy(): void {
    this.unlockScroll();
  }

  protected async openDialog(event: Event): Promise<void> {
    this.trigger = event.target as HTMLElement;
    this.open.set(true);
    this.selected.set(null);
    this.lockScroll();
    await this.loadVersions();
    queueMicrotask(() => this.focusDialog());
  }

  protected close(): void {
    this.open.set(false);
    this.selected.set(null);
    this.unlockScroll();
    this.trigger?.focus?.();
  }

  protected onBackdrop(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.close();
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.stopPropagation();
      this.close();
      return;
    }
    if (event.key === 'Tab') this.trapFocus(event);
  }

  private async loadVersions(): Promise<void> {
    this.loading.set(true);
    try {
      const list = await firstValueFrom(this.lessonService.getVersions(this.lessonId));
      this.versions.set(list);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.versions.loadError'));
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  protected async view(versionNumber: number): Promise<void> {
    this.viewLoading.set(true);
    try {
      const detail = await firstValueFrom(this.lessonService.getVersion(this.lessonId, versionNumber));
      this.selected.set(detail);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.versions.viewError'));
    } finally {
      this.viewLoading.set(false);
      this.cdr.markForCheck();
    }
  }

  protected backToList(): void {
    this.selected.set(null);
  }

  protected async restore(versionNumber: number): Promise<void> {
    if (this.restoring()) return;
    const confirmed = typeof window === 'undefined'
      ? true
      : window.confirm(this.translate.instant('tutorial.versions.restoreConfirm', { version: versionNumber }));
    if (!confirmed) return;

    this.restoring.set(true);
    try {
      await firstValueFrom(this.lessonService.restoreVersion(this.lessonId, versionNumber));
      this.toaster.success(this.translate.instant('tutorial.versions.restored', { version: versionNumber }));
      this.close();
      this.restored.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.versions.restoreError'));
    } finally {
      this.restoring.set(false);
      this.cdr.markForCheck();
    }
  }

  protected editorName(editor?: UserPreview | null): string {
    if (!editor) return this.translate.instant('tutorial.versions.unknownEditor');
    return editor.username?.trim() || editor.slug;
  }

  /** Difficulté normalisée 1..3 ; null si non renseignée. */
  protected difficultyOf(value: number | null | undefined): number | null {
    return value == null ? null : Math.min(3, Math.max(1, value));
  }

  protected readonly difficultyScale = [1, 2, 3] as const;

  // --- Focus trap / scroll lock ---------------------------------------------

  private focusDialog(): void {
    const root = this.dialogRef()?.nativeElement;
    if (!root) return;
    const focusable = this.focusable(root);
    (focusable[0] ?? root).focus();
  }

  private trapFocus(event: KeyboardEvent): void {
    const root = this.dialogRef()?.nativeElement;
    if (!root) return;
    const focusable = this.focusable(root);
    if (focusable.length === 0) return;

    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    const active = document.activeElement;

    if (event.shiftKey && active === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && active === last) {
      event.preventDefault();
      first.focus();
    }
  }

  private focusable(root: HTMLElement): HTMLElement[] {
    return Array.from(
      root.querySelectorAll<HTMLElement>(
        'a[href], button:not([disabled]), [tabindex]:not([tabindex="-1"])',
      ),
    ).filter((el) => el.offsetParent !== null || el === document.activeElement);
  }

  private lockScroll(): void {
    if (typeof document !== 'undefined') document.body.classList.add('nav-drawer-locked');
  }

  private unlockScroll(): void {
    if (typeof document !== 'undefined') document.body.classList.remove('nav-drawer-locked');
  }
}
