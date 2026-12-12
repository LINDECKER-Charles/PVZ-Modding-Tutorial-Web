import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { AvatarComponent } from '../avatar/avatar.component';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

/**
 * Lien auteur réutilisable : avatar (`app-avatar`, résolu par slug) + pseudo,
 * tous deux cliquables vers le profil public `/<lang>/profil/<slug>` (via `locLink`).
 *
 * Mutualise l'affichage auteur des cartes forum et des pages tutoriel (mini-cours /
 * module) afin d'éviter la duplication du markup et d'unifier le comportement (a11y,
 * fallback initiale, srcset WebP de l'avatar).
 *
 * Imbrication de liens : quand l'élément vit dans une carte déjà cliquable (ex. carte
 * de sujet liée au topic), activer `stopPropagation` pour isoler le clic du lien
 * profil et ne pas déclencher la navigation de la carte. Le markup reste un `<a>`
 * frère (jamais imbriqué) du lien de la carte : la responsabilité de ne pas imbriquer
 * physiquement les `<a>` incombe à l'appelant.
 *
 * Signal-first / OnPush. Le pseudo n'est rendu que si `showName` (défaut: vrai).
 *
 * Nom accessible : le pseudo visible quand il est affiché (WCAG 2.5.3, le libellé visible
 * doit figurer dans le nom accessible) ; `aria-label` « Voir le profil de … » seulement
 * pour l'avatar seul.
 */
@Component({
  selector: 'app-author-link',
  standalone: true,
  imports: [RouterLink, TranslateModule, AvatarComponent, LocLinkPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a
      class="author-link"
      [class.name-hidden]="!showName()"
      [routerLink]="['/profil', slug()] | locLink"
      [attr.aria-label]="showName() ? null : ('social.viewProfileOf' | translate: { name: displayName() })"
      (click)="onClick($event)"
    >
      <app-avatar
        [slug]="slug()"
        [username]="displayName()"
        [hasAvatar]="hasAvatar()"
        [size]="size()"
        [srcset]="srcset()"
      ></app-avatar>
      @if (showName()) {
        <span class="author-link-name">{{ displayName() }}</span>
      }
    </a>
  `,
  styles: [
    `
      .author-link {
        display: inline-flex;
        align-items: center;
        gap: 0.45rem;
        min-width: 0;
        color: inherit;
        text-decoration: none;
        border-radius: 999px;
      }
      .author-link.name-hidden {
        gap: 0;
      }
      .author-link-name {
        font-weight: 600;
        color: var(--ink-strong, inherit);
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
        transition: color 0.15s ease;
      }
      .author-link:hover .author-link-name,
      .author-link:focus-visible .author-link-name {
        color: var(--accent, var(--gold-fusion, currentColor));
        text-decoration: underline;
        text-underline-offset: 2px;
      }
      .author-link:focus-visible {
        outline: 2px solid var(--accent, var(--gold-fusion, currentColor));
        outline-offset: 2px;
      }
    `,
  ],
})
export class AuthorLinkComponent {
  /** Slug de l'auteur : clé de résolution avatar ET cible du lien profil public. */
  public readonly slug = input.required<string>();
  /** Nom affiché ; à défaut, le slug est utilisé comme libellé. */
  public readonly username = input<string | null | undefined>(null);
  /** Photo de profil uploadée (aperçu API) : `false` évite la requête d'avatar vouée au 404. */
  public readonly hasAvatar = input<boolean | null | undefined>(undefined);
  /** Diamètre de l'avatar en pixels. */
  public readonly size = input<number>(30);
  /** Active les variantes WebP `<picture>`/`srcset` de l'avatar (feature 18). */
  public readonly srcset = input<boolean>(false);
  /** Affiche le pseudo à côté de l'avatar (défaut: vrai). */
  public readonly showName = input<boolean>(true);
  /**
   * Stoppe la propagation du clic : indispensable quand le lien vit dans une carte
   * cliquable, pour ne pas déclencher la navigation parente.
   */
  public readonly stopPropagation = input<boolean>(false);

  public readonly displayName = computed(
    () => this.username()?.trim() || this.slug(),
  );

  protected onClick(event: MouseEvent): void {
    if (this.stopPropagation()) {
      event.stopPropagation();
    }
  }
}
