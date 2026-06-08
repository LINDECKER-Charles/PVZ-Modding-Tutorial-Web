import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, Input, computed, inject, signal } from '@angular/core';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

@Component({
  selector: 'app-supporter-badge',
  standalone: true,
  imports: [CommonModule, TranslateModule],
  templateUrl: './supporter-badge.component.html',
  styleUrl: './supporter-badge.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SupporterBadgeComponent {
  private readonly _since = signal<string | null | undefined>(null);
  private readonly t = inject(TranslateService);

  @Input({ required: true })
  set since(value: string | null | undefined) {
    this._since.set(value);
  }

  @Input() size: 'sm' | 'md' = 'sm';
  @Input() label: boolean = false;

  public readonly isSupporter = computed(() => !!this._since());

  public readonly durationLabel = computed<string>(() => {
    const raw = this._since();
    if (!raw) return '';

    const since = new Date(raw);
    const now = new Date();
    const diffMs = now.getTime() - since.getTime();
    const days = Math.floor(diffMs / (1000 * 60 * 60 * 24));

    if (days < 1) return this.t.instant('shared.supporterBadge.today');
    if (days < 30) return this.t.instant('shared.supporterBadge.days', { count: days });

    const months = Math.floor(days / 30);
    if (months < 12) return this.t.instant('shared.supporterBadge.months', { count: months });

    const years = Math.floor(days / 365);
    return this.t.instant('shared.supporterBadge.years', { count: years });
  });

  public readonly supporterTitle = computed<string>(() =>
    this.t.instant('shared.supporterBadge.title', { duration: this.durationLabel() })
  );
}
