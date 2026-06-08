import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { TopicListItem, UserPreview } from '../../../models/forum/forum.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

/**
 * Carte de sujet réutilisable (forum + recherche unifiée).
 * Émet `tagClick` ; quand aucun écouteur n'est branché, les tags restent
 * lisibles mais inertes (mode lecture seule pour la page de recherche).
 */
@Component({
  selector: 'app-topic-card',
  standalone: true,
  imports: [RouterLink, DatePipe, TranslateModule,  LocLinkPipe],
  templateUrl: './topic-card.html',
  styleUrl: './topic-card.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopicCardComponent {

  @Input({ required: true }) topic!: TopicListItem;
  /** Active l'interaction sur les puces de tag (sinon affichage statique). */
  @Input() interactiveTags = true;

  @Output() readonly tagClick = new EventEmitter<string>();

  public authorName(author?: UserPreview): string {
    if (!author) return 'Anonyme';
    return author.username?.trim() || author.slug;
  }

  public onTag(tag: string): void {
    if (this.interactiveTags) this.tagClick.emit(tag);
  }
}
