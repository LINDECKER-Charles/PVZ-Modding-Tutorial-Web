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
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import {
  ReactionSummary,
  ReactionTarget,
  ReactionType,
} from '../../../../models/forum/forum.model';
import { ReactionService } from '../../../../services/request/forum/reaction.service';
import { AuthService } from '../../../../services/request/auth.service';
import { ToastService } from '../../../../services/toaster/toast.service';
import { spriteAvif, spriteWebp } from '../../../../services/utils/sprite-derivatives';
import { apiErrorMessage } from '../../../../core/api-error';

interface ReactionView {
  type: ReactionType;
  icon: string;
  iconAvif: string | null;
  iconWebp: string | null;
  label: string;
  labelKey: string;
  count: number;
  reactedByMe: boolean;
}

// Mapping purement front : les clés (`thumbs_up`…`bug`) restent celles stockées en
// base (enum ReactionType côté back) ; seule la représentation visuelle change, donc
// aucune migration. Icônes issues du pack PvZ Fusion (public/assets/pvzf/).
// `thumbs_up`/`thumbs_down` ne sont PAS listés ici : ce sont des votes (PP-F2),
// rendus par le contrôle up/down dédié de comment-thread, pas comme « emoji ».
const REACTION_DEFS: ReadonlyArray<{ type: ReactionType; icon: string; labelKey: string }> = [
  { type: 'heart', icon: 'assets/pvzf/plant.png', labelKey: 'forum.reactions.heart' },
  { type: 'tada', icon: 'assets/pvzf/golden-bean.png', labelKey: 'forum.reactions.tada' },
  { type: 'rocket', icon: 'assets/pvzf/arrow.png', labelKey: 'forum.reactions.rocket' },
  { type: 'eyes', icon: 'assets/pvzf/brain.png', labelKey: 'forum.reactions.eyes' },
  { type: 'bug', icon: 'assets/pvzf/warning.png', labelKey: 'forum.reactions.bug' },
];

@Component({
  selector: 'app-reaction-bar',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './reaction-bar.html',
  styleUrl: './reaction-bar.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReactionBarComponent {
  private readonly reactionService = inject(ReactionService);
  private readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);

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
        icon: def.icon,
        iconAvif: spriteAvif(def.icon),
        iconWebp: spriteWebp(def.icon),
        label: this.translate.instant(def.labelKey),
        labelKey: def.labelKey,
        count: match?.count ?? 0,
        reactedByMe: match?.reactedByMe ?? false,
      };
    });
  });

  protected async toggle(type: ReactionType): Promise<void> {
    if (!this.auth.isLogged()) {
      this.toaster.warning(this.translate.instant('forum.reactions.loginToReact'));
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
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.reactions.toggleError'));
    } finally {
      this.pending.set(null);
      this.cdr.markForCheck();
    }
  }
}
