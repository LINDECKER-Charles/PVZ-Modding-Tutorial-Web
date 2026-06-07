import { CommonModule } from '@angular/common';
import { Component, Input, computed, signal } from '@angular/core';

@Component({
  selector: 'app-supporter-badge',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './supporter-badge.component.html',
  styleUrl: './supporter-badge.component.css',
})
export class SupporterBadgeComponent {
  private readonly _since = signal<string | null | undefined>(null);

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

    if (days < 1) return "Aujourd'hui";
    if (days < 30) return `${days} j`;

    const months = Math.floor(days / 30);
    if (months < 12) return `${months} mois`;

    const years = Math.floor(days / 365);
    return years === 1 ? '1 an' : `${years} ans`;
  });
}
