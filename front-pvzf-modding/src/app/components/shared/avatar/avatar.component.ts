import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  signal,
} from '@angular/core';
import {
  AVATAR_VARIANT_WIDTHS,
  avatarSrcsetForSlug,
  avatarUrlForSlug,
} from '../../../services/utils/avatar-url';

/**
 * Avatar utilisateur partagé.
 *
 * Affiche la photo de profil résolue depuis le `slug` (endpoint blob public, cf.
 * `avatarUrlForSlug`) et bascule sur un fallback initiale (lettre + couleur dérivée
 * du nom) si aucun slug n'est disponible OU si l'image échoue à charger (404 = pas
 * de photo). Signal-first / OnPush, sans état muté en async.
 *
 * Formats alternatifs (feature 18) : quand `srcset` est activé, l'image est rendue en
 * `<picture><img srcset sizes>` pour servir les variantes WebP optimisées (32/64/128/256).
 * Le back retombe sur la pleine taille pour toute largeur absente : le rendu reste robuste.
 *
 * Backward-compatible : sans `srcset` (défaut), le rendu est strictement identique à
 * l'historique (`<img src>` pleine taille). `userId` est un input OPTIONNEL inutile au
 * rendu (la résolution se fait par slug) ; il existe pour les appelants qui ne disposent
 * que de l'id — il n'altère pas le comportement.
 *
 * `hasAvatar` (exposé par l'API sur les aperçus utilisateur) : à `false`, l'initiale est
 * affichée sans appeler l'endpoint, qui répondrait 404 ; inconnu (non fourni), l'image est
 * tentée comme avant.
 *
 * Usage : `<app-avatar [slug]="user.slug" [username]="user.username" [hasAvatar]="user.hasAvatar" [size]="40" />`
 */
@Component({
  selector: 'app-avatar',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span
      class="avatar"
      [style.width.px]="size()"
      [style.height.px]="size()"
      [style.fontSize.px]="size() * 0.42"
      [style.background]="showImage() ? null : fallbackColor()"
      aria-hidden="true"
    >
      @if (showImage()) {
        @if (srcsetValue(); as set) {
          <picture>
            <source type="image/webp" [srcset]="set" [attr.sizes]="sizesAttr()" />
            <img
              class="avatar-img"
              [src]="src()"
              alt=""
              loading="lazy"
              decoding="async"
              (error)="onError()"
            />
          </picture>
        } @else {
          <img class="avatar-img" [src]="src()" alt="" loading="lazy" (error)="onError()" />
        }
      } @else {
        <span class="avatar-letter">{{ initial() }}</span>
      }
    </span>
  `,
  styles: [
    `
      .avatar {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        border-radius: 50%;
        overflow: hidden;
        flex-shrink: 0;
        color: var(--ink-inverse);
        font-family: var(--font-head);
        font-weight: 700;
        line-height: 1;
        /* Contour épais "peint main" + ombre sticker, signature PvZ. */
        border: 2.5px solid var(--outline);
        box-shadow: var(--shadow-xs);
        user-select: none;
      }
      .avatar picture {
        display: block;
        width: 100%;
        height: 100%;
      }
      .avatar-img {
        width: 100%;
        height: 100%;
        object-fit: cover;
        display: block;
      }
    `,
  ],
})
export class AvatarComponent {
  /** Slug de l'utilisateur : clé de résolution de la photo via l'endpoint blob public. */
  public readonly slug = input<string | null | undefined>(null);
  /** Nom affiché : source de l'initiale et de la couleur du fallback. */
  public readonly username = input<string | null | undefined>(null);
  /** Diamètre en pixels. */
  public readonly size = input<number>(40);
  /**
   * Identifiant utilisateur OPTIONNEL. Non requis au rendu (la résolution de l'avatar se
   * fait par slug via l'endpoint blob) ; présent pour les appelants qui ne disposent que de
   * l'id. N'altère pas le comportement existant.
   */
  public readonly userId = input<number | string | null | undefined>(null);
  /**
   * Active le rendu `<picture>`/`srcset` des variantes WebP (feature 18). Désactivé par
   * défaut : sans ce flag, le rendu reste strictement identique à l'historique
   * (`<img src>` pleine taille) — backward-compatible pour tous les appelants existants.
   */
  public readonly srcset = input<boolean>(false);
  /** Photo de profil uploadée ? `false` : pas de requête ; non fourni : image tentée. */
  public readonly hasAvatar = input<boolean | null | undefined>(undefined);

  /**
   * URL dont le chargement a échoué : bascule sur l'initiale pour CETTE image seulement
   * (un composant réutilisé pour un autre membre retente sa propre photo).
   */
  private readonly failedSrc = signal<string | null>(null);

  public readonly src = computed(() => (this.hasAvatar() === false ? null : avatarUrlForSlug(this.slug())));

  public readonly showImage = computed(() => {
    const src = this.src();
    return src !== null && src !== this.failedSrc();
  });

  /**
   * Valeur `srcset` (variantes blob `?w=`) quand le rendu optimisé est activé et qu'un slug
   * existe ; `null` sinon (l'`<img src>` pleine taille est alors utilisé seul).
   */
  public readonly srcsetValue = computed(() =>
    this.srcset() && this.src() !== null ? avatarSrcsetForSlug(this.slug()) : null,
  );

  /**
   * Attribut `sizes` : l'avatar est un carré de `size()` px (DPR géré par le navigateur via
   * les largeurs du srcset). On borne au max des variantes pour ne jamais réclamer plus grand.
   */
  public readonly sizesAttr = computed(() => {
    const max = AVATAR_VARIANT_WIDTHS[AVATAR_VARIANT_WIDTHS.length - 1];
    return `${Math.min(this.size(), max)}px`;
  });

  public readonly initial = computed(() => {
    const name = (this.username() ?? this.slug() ?? '?').trim();
    return name.length > 0 ? name.charAt(0).toUpperCase() : '?';
  });

  /**
   * Couleur de fond déterministe dérivée du nom (HSL) : avatars stables et distincts
   * sans table de correspondance.
   */
  public readonly fallbackColor = computed(() => {
    const seed = (this.username() ?? this.slug() ?? '').trim();
    if (!seed) return 'var(--gradient-accent)';
    let hash = 0;
    for (let i = 0; i < seed.length; i++) {
      hash = (hash << 5) - hash + seed.charCodeAt(i);
      hash |= 0;
    }
    const hue = Math.abs(hash) % 360;
    return `hsl(${hue}, 55%, 45%)`;
  });

  protected onError(): void {
    this.failedSrc.set(this.src());
  }
}
