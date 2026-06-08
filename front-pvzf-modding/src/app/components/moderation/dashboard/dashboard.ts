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
import { firstValueFrom } from 'rxjs';
import { TranslateModule } from '@ngx-translate/core';

import { ModerationService } from '../../../services/request/moderation/moderation.service';
import { AuthService } from '../../../services/request/auth.service';
import { TopicCardComponent } from '../../forum/topic-card/topic-card';
import { ModerationBucket, ModerationDashboard } from '../../../models/moderation/moderation.model';
import { LessonListItem } from '../../../models/tutorial/tutorial.model';

interface DashboardSection {
  key: 'myDrafts' | 'needsReview' | 'recentlyUpdated';
  titleKey: string;
  emptyKey: string;
  bucket: ModerationBucket;
  count: number;
}

@Component({
  selector: 'app-moderation-dashboard',
  standalone: true,
  imports: [RouterLink, TranslateModule, TopicCardComponent],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModerationDashboardComponent implements OnInit {

  private readonly moderationService = inject(ModerationService);
  private readonly auth = inject(AuthService);
  private readonly cdr = inject(ChangeDetectorRef);

  protected readonly loading = signal<boolean>(true);
  protected readonly hasError = signal<boolean>(false);
  protected readonly dashboard = signal<ModerationDashboard | null>(null);

  protected readonly isAdmin = computed(() => this.auth.isAdminSignal());

  /** Sections affichées ; « needsReview » masquée si vide (non-admins toujours vide). */
  protected readonly sections = computed<DashboardSection[]>(() => {
    const data = this.dashboard();
    if (!data) return [];

    const build = (
      key: DashboardSection['key'],
      titleKey: string,
      emptyKey: string,
      bucket: ModerationBucket,
    ): DashboardSection => ({
      key,
      titleKey,
      emptyKey,
      bucket,
      count: bucket.lessons.length + bucket.topics.length,
    });

    const all: DashboardSection[] = [
      build('myDrafts', 'moderation.sections.myDrafts', 'moderation.empty.myDrafts', data.myDrafts),
      build('needsReview', 'moderation.sections.needsReview', 'moderation.empty.needsReview', data.needsReview),
      build('recentlyUpdated', 'moderation.sections.recentlyUpdated', 'moderation.empty.recentlyUpdated', data.recentlyUpdated),
    ];

    // « Needs review » n'a de sens que pour ADMIN+ ; masquée si totalement vide.
    return all.filter((s) => s.key !== 'needsReview' || s.count > 0);
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.hasError.set(false);
    try {
      const data = await firstValueFrom(this.moderationService.getDashboard());
      this.dashboard.set(data);
    } catch (error) {
      console.error(error);
      this.hasError.set(true);
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  protected isDraft(lesson: LessonListItem): boolean {
    return lesson.status !== 'published';
  }

  protected trackLesson(_index: number, lesson: LessonListItem): number {
    return lesson.id;
  }

  protected trackTopic(_index: number, topic: { id: number }): number {
    return topic.id;
  }
}
