import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, computed, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { TopicListItem, UserPreview } from '../../../models/forum/forum.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { CategoryLabelPipe } from '../../../pipes/category-label.pipe';
import { RoleBadgeComponent } from '../../shared/role-badge/role-badge.component';
import { IconComponent } from '../../shared/icon/icon.component';
import { AuthorLinkComponent } from '../../shared/author-link/author-link';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';

/**
 * Carte de sujet refondue (forum + recherche unifiee).
 *
 * Habillage « almanach » : pills de type, badges d'etat riches (epingle, verrouille,
 * resolu, chaud), extrait, tags, et pied avec compteurs illustres (reponses, reactions,
 * vues), drapeau de langue et upvote inline.
 *
 * Degradation gracieuse des champs backend optionnels : `viewCount` (compteur de vues),
 * `myVote` (etat « mine » de l'upvote) et `isHot` (badge chaud) sont masques ou neutres
 * tant que l'API de liste ne les expose pas.
 *
 * Emet `tagClick` ; quand aucun ecouteur n'est branche, les tags restent lisibles mais
 * inertes (mode lecture seule pour la page de recherche). Emet aussi `voteClick` pour un
 * upvote inline optionnel — non branche backend pour l'instant (lecture seule par defaut).
 */
@Component({
  selector: 'app-topic-card',
  standalone: true,
  imports: [
    RouterLink,
    DatePipe,
    TranslateModule,
    LocLinkPipe,
    CategoryLabelPipe,
    RoleBadgeComponent,
    IconComponent,
    AuthorLinkComponent,
    PvzfSpriteComponent,
  ],
  templateUrl: './topic-card.html',
  styleUrl: './topic-card.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopicCardComponent {

  private readonly _topic = signal<TopicListItem | null>(null);

  @Input({ required: true })
  set topic(value: TopicListItem) {
    this._topic.set(value);
  }
  get topic(): TopicListItem {
    return this._topic()!;
  }

  /** Active l'interaction sur les puces de tag (sinon affichage statique). */
  @Input() interactiveTags = true;
  /**
   * Rend l'upvote inline cliquable (emet `voteClick`). Faux par defaut : la carte
   * affiche le score sans permettre le vote tant que le flux n'est pas branche.
   */
  @Input() interactiveVote = false;

  @Output() readonly tagClick = new EventEmitter<string>();
  @Output() readonly voteClick = new EventEmitter<TopicListItem>();

  /** Vrai si le compteur de vues est exploitable (champ optionnel renseigne). */
  protected readonly hasViews = computed<boolean>(() => {
    const v = this._topic()?.viewCount;
    return v !== null && v !== undefined;
  });

  /** Vrai si l'utilisateur courant a vote pour ce sujet (etat « mine » de l'upvote). */
  protected readonly hasUpvoted = computed<boolean>(() => this._topic()?.myVote === 1);

  /**
   * Sujet non publie (brouillon / archive). Seuls son auteur et les ADMIN+ le recoivent
   * de l'API : la carte affiche le badge de statut et un acces direct a l'edition.
   */
  protected readonly isUnpublished = computed<boolean>(() => {
    const status = this._topic()?.status;
    return status != null && status !== 'published';
  });

  /** Vrai si le sujet est marque « chaud » par le back (badge Hot). */
  protected readonly isHot = computed<boolean>(() => this._topic()?.isHot === true);

  /** Code langue affiche en drapeau textuel (ex. « EN »), null si inconnu. */
  protected readonly langFlag = computed<string | null>(() => {
    const lang = this._topic()?.language?.trim();
    if (!lang) return null;
    return lang.split('-')[0].toUpperCase();
  });

  public authorName(author?: UserPreview): string {
    if (!author) return 'Anonyme';
    return author.username?.trim() || author.slug;
  }

  public onTag(tag: string): void {
    if (this.interactiveTags) this.tagClick.emit(tag);
  }

  public onVote(event: Event): void {
    if (!this.interactiveVote) return;
    // L'upvote vit dans une carte cliquable (lien titre) : on isole le clic.
    event.stopPropagation();
    event.preventDefault();
    const topic = this._topic();
    if (topic) this.voteClick.emit(topic);
  }
}
