import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  CdkDragDrop,
  DragDropModule,
  moveItemInArray,
} from '@angular/cdk/drag-drop';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { ModuleService } from '../../../services/request/tutorial/module.service';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import {
  LessonListItem,
  ModuleDetail,
  TUTORIAL_LANGUAGES,
} from '../../../models/tutorial/tutorial.model';

@Component({
  selector: 'app-tutorial-curriculum',
  standalone: true,
  imports: [RouterLink, DragDropModule, TranslateModule],
  templateUrl: './curriculum.html',
  styleUrl: './curriculum.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CurriculumComponent implements OnInit {

  private readonly moduleService = inject(ModuleService);
  private readonly lessonService = inject(LessonService);
  protected readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);

  protected readonly languages = TUTORIAL_LANGUAGES;
  /** Mode réorganisation (drag-and-drop) — MODDER+ uniquement. */
  protected readonly reorderMode = signal<boolean>(false);

  /** Sommaire complet : modules du cursus avec leurs mini-cours. */
  protected readonly modules = signal<ModuleDetail[]>([]);
  protected readonly loading = signal<boolean>(true);
  protected readonly hasError = signal<boolean>(false);

  protected readonly language = signal<string>('fr');
  protected readonly allLanguages = signal<boolean>(false);
  /** Prévisualisation des brouillons (MODDER+ uniquement). */
  protected readonly includeDrafts = signal<boolean>(false);

  protected readonly isModder = computed(() => this.auth.isModderSignal());
  protected readonly isEmpty = computed(() => !this.loading() && this.modules().length === 0);

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.hasError.set(false);

    const drafts = this.includeDrafts() && this.isModder();

    try {
      const list = await firstValueFrom(
        this.moduleService.listCurriculum({
          language: this.allLanguages() ? undefined : this.language(),
          allLanguages: this.allLanguages() || undefined,
          includeDrafts: drafts || undefined,
        }),
      );

      // Détail de chaque module (mini-cours ordonnés) en parallèle pour le sommaire.
      const details = await Promise.all(
        list.map((m) => firstValueFrom(this.moduleService.getBySlug(m.slug, drafts))),
      );
      this.modules.set(details.filter((d): d is ModuleDetail => d != null));
    } catch (error: any) {
      console.error(error);
      this.hasError.set(true);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.curriculum.errorLoad'));
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  protected onLanguageChange(event: Event): void {
    this.language.set((event.target as HTMLSelectElement).value);
    void this.load();
  }

  protected async toggleAllLanguages(): Promise<void> {
    this.allLanguages.update((v) => !v);
    await this.load();
  }

  protected async toggleDrafts(): Promise<void> {
    if (!this.isModder()) return;
    this.includeDrafts.update((v) => !v);
    await this.load();
  }

  protected toggleReorder(): void {
    if (!this.isModder()) return;
    this.reorderMode.update((v) => !v);
  }

  /** Réordonne les modules du cursus puis persiste la nouvelle position. */
  protected async dropModule(event: CdkDragDrop<ModuleDetail[]>): Promise<void> {
    if (event.previousIndex === event.currentIndex) return;

    const reordered = [...this.modules()];
    moveItemInArray(reordered, event.previousIndex, event.currentIndex);
    this.modules.set(reordered);

    await this.persistOrder(
      () => this.moduleService.reorder(reordered.map((m) => m.id)),
      this.translate.instant('tutorial.curriculum.orderModulesSaved'),
    );
  }

  /** Réordonne les mini-cours d'un module puis persiste. */
  protected async dropLesson(event: CdkDragDrop<LessonListItem[]>, moduleId: number): Promise<void> {
    if (event.previousIndex === event.currentIndex) return;

    const modules = this.modules();
    const target = modules.find((m) => m.id === moduleId);
    if (!target) return;

    const lessons = [...target.lessons];
    moveItemInArray(lessons, event.previousIndex, event.currentIndex);
    this.modules.set(modules.map((m) => (m.id === moduleId ? { ...m, lessons } : m)));

    await this.persistOrder(
      () => this.lessonService.reorder(moduleId, lessons.map((l) => l.id)),
      this.translate.instant('tutorial.curriculum.orderLessonsSaved'),
    );
  }

  private async persistOrder(
    action: () => ReturnType<ModuleService['reorder']>,
    successMessage: string,
  ): Promise<void> {
    try {
      await firstValueFrom(action());
      this.toaster.success(successMessage);
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? this.translate.instant('tutorial.curriculum.errorReorder'));
      // L'état local diverge : on recharge la vérité serveur.
      await this.load();
    } finally {
      this.cdr.markForCheck();
    }
  }

  protected trackBySlug(_index: number, item: { slug: string }): string {
    return item.slug;
  }
}
