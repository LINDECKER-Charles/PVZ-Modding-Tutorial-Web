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
import { TopicDetail, UserPreview } from '../../../models/forum/forum.model';
import { TopicService } from '../../../services/request/forum/topic.service';
import { UserRequestService } from '../../../services/request/user/user-request.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { ReactionBarComponent } from './reaction-bar/reaction-bar';
import { CommentThreadComponent } from './comment-thread/comment-thread';

@Component({
  selector: 'app-topic-detail',
  standalone: true,
  imports: [RouterLink, DatePipe, ReactionBarComponent, CommentThreadComponent],
  templateUrl: './topic-detail.html',
  styleUrl: './topic-detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopicDetailComponent implements OnInit {
  protected readonly md = inject(MarkdownService);
  protected readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly topicService = inject(TopicService);
  private readonly userRequest = inject(UserRequestService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);

  protected readonly topic = signal<TopicDetail | null>(null);
  protected readonly loading = signal<boolean>(true);
  protected readonly notFound = signal<boolean>(false);
  protected readonly mutating = signal<boolean>(false);

  private readonly slug = signal<string>('');
  private readonly currentUserSlug = signal<string | null>(null);

  protected readonly bodyHtml = computed(() => {
    const t = this.topic();
    return t ? this.md.render(t.bodyMarkdown) : '';
  });

  /** Snippets triés par `order` croissant pour un rendu stable. */
  protected readonly sortedSnippets = computed(() => {
    const t = this.topic();
    return t ? [...t.snippets].sort((a, b) => a.order - b.order) : [];
  });

  protected readonly isResolved = computed(() => {
    const t = this.topic();
    return !!t && t.acceptedAnswerId != null;
  });

  /** Auteur du topic == utilisateur courant (ownership via slug). */
  protected readonly isOwner = computed(() => {
    const t = this.topic();
    const slug = this.currentUserSlug();
    return !!t && slug !== null && slug === t.author?.slug;
  });

  // --- Gating des actions ---------------------------------------------------
  protected readonly canManage = computed(() => this.isOwner() || this.auth.isAdmin());
  protected readonly canPublish = computed(() => this.topic()?.status === 'draft' && this.isOwner());
  protected readonly canModerate = computed(() => this.auth.isAdmin());

  async ngOnInit(): Promise<void> {
    if (this.auth.isLogged()) {
      try {
        const user = await firstValueFrom(this.userRequest.getUser());
        this.currentUserSlug.set(user.slug ?? null);
      } catch (error) {
        console.error(error);
      }
    }

    const slug = this.route.snapshot.paramMap.get('slug') ?? '';
    this.slug.set(slug);
    await this.loadTopic();
  }

  public async reloadTopic(): Promise<void> {
    await this.loadTopic(false);
  }

  private async loadTopic(showLoading = true): Promise<void> {
    if (showLoading) {
      this.loading.set(true);
    }
    this.notFound.set(false);

    try {
      const topic = await firstValueFrom(this.topicService.getBySlug(this.slug()));
      this.topic.set(topic);
    } catch (error: any) {
      console.error(error);
      if (error?.status === 404) {
        this.notFound.set(true);
      } else {
        this.toaster.error(error?.error?.message ?? 'Impossible de charger le sujet.');
      }
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  protected displayName(author?: UserPreview | null): string {
    if (!author) return 'Utilisateur inconnu';
    return author.username?.trim() || author.slug;
  }

  // --- Actions --------------------------------------------------------------

  protected async publish(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.topicService.publish(t.id),
      'Sujet publié.',
      () => this.loadTopic(false)
    );
  }

  protected async remove(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.topicService.delete(t.id),
      'Sujet supprimé.',
      async () => {
        await this.router.navigate(['/forum']);
      }
    );
  }

  protected async togglePin(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.topicService.pin(t.id, !t.isPinned),
      t.isPinned ? 'Sujet désépinglé.' : 'Sujet épinglé.',
      () => this.loadTopic(false)
    );
  }

  protected async toggleLock(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.topicService.lock(t.id, !t.isLocked),
      t.isLocked ? 'Sujet déverrouillé.' : 'Sujet verrouillé.',
      () => this.loadTopic(false)
    );
  }

  private async run(
    action: () => ReturnType<TopicService['publish']>,
    successMessage: string,
    onSuccess: () => void | Promise<void>
  ): Promise<void> {
    this.mutating.set(true);
    try {
      await firstValueFrom(action());
      this.toaster.success(successMessage);
      await onSuccess();
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? 'Une erreur est survenue.');
    } finally {
      this.mutating.set(false);
      this.cdr.markForCheck();
    }
  }
}
