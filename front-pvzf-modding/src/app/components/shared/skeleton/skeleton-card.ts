import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * Squelette de carte (en-tête à pastilles, titre, lignes, pied auteur).
 * Décoratif (`aria-hidden`) : reproduit la silhouette d'une carte de liste.
 */
@Component({
  selector: 'app-skeleton-card',
  standalone: true,
  templateUrl: './skeleton-card.html',
  styleUrl: './skeleton.css',
  host: { 'aria-hidden': 'true' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkeletonCardComponent {}
