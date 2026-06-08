import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  EventEmitter,
  Input,
  Output,
  computed,
  inject,
  signal,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  ReactionSummary,
  ReactionTarget,
  ReactionType,
} from '../../../../models/forum/forum.model';
import { ReactionService } from '../../../../services/request/forum/reaction.service';
import { AuthService } from '../../../../services/request/auth.service';
import { ToastService } from '../../../../services/toaster/toast.service';

interface ReactionView {
  type: ReactionType;
  emoji: string;
  label: string;
  count: number;
  reactedByMe: boolean;
}

const REACTION_DEFS: ReadonlyArray<{ type: ReactionType; emoji: string; label: string }> = [
  { type: 'thumbs_up', emoji: '👍', label: 'Pouce levé' },
  { type: 'heart', emoji: '❤️', label: 'Coup de cœur' },
  { type: 'tada', emoji: '🎉', label: 'Bravo' },
  { type: 'rocket', emoji: '🚀', label: 'Décollage' },
  { type: 'eyes', emoji: '👀', label: 'Intéressé' },
  { type: 'bug', emoji: '🐛', label: 'Bug' },
];

@Component({
  selector: 'app-reaction-bar',
  standalone: true,
  imports: [],
  templateUrl: './reaction-bar.html',
  styleUrl: './reaction-bar.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReactionBarComponent {
  private readonly reactionService = inject(ReactionService);
  private readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);

  @Input({ required: true }) target!: ReactionTarget;
  @Input({ required: true }) targetId!: number;

  @Input()
  set reactions(value: ReactionSummary[] | null | undefined) {
    this.reactionsState.set(value ?? []);
  }

  @Output() changed = new EventEmitter<void>();

  private readonly reactionsState = signal<ReactionSummary[]>([]);
  protected readonly pending = signal<ReactionType | null>(null);

  protected readonly views = computed<ReactionView[]>(() => {
    const summaries = this.reactionsState();
    return REACTION_DEFS.map((def) => {
      const match = summaries.find((s) => s.type === def.type);
      return {
        type: def.type,
        emoji: def.emoji,
        label: def.label,
        count: match?.count ?? 0,
        reactedByMe: match?.reactedByMe ?? false,
      };
    });
  });

  protected async toggle(type: ReactionType): Promise<void> {
    if (!this.auth.isLogged()) {
      this.toaster.warning('Connectez-vous pour réagir.');
      return;
    }

    if (this.pending() !== null) {
      return;
    }

    this.pending.set(type);

    try {
      await firstValueFrom(
        this.reactionService.toggle({
          target: this.target,
          targetId: this.targetId,
          type,
        })
      );
      this.changed.emit();
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? 'Impossible d’enregistrer la réaction.');
    } finally {
      this.pending.set(null);
      this.cdr.markForCheck();
    }
  }
}
