import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Squelette de chargement : N lignes scintillantes de largeurs variables.
 * Décoratif (`aria-hidden`) : le conteneur appelant porte l'état `aria-busy`.
 */
@Component({
  selector: 'app-skeleton-lines',
  standalone: true,
  templateUrl: './skeleton-lines.html',
  styleUrl: './skeleton.css',
  host: { 'aria-hidden': 'true' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkeletonLinesComponent {
  /** Nombre de lignes. */
  readonly lines = input<number>(5);
  /** Largeurs (cyclées si moins nombreuses que `lines`). */
  readonly widths = input<readonly string[]>([
    '100%',
    '96%',
    '88%',
    '100%',
    '64%',
    '92%',
    '78%',
  ]);

  protected readonly rows = computed(() => {
    const w = this.widths();
    const n = Math.max(0, Math.floor(this.lines()));
    return Array.from({ length: n }, (_, i) => w[i % w.length] ?? '100%');
  });
}
