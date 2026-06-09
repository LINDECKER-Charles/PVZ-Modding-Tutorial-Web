import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  signal,
} from '@angular/core';
import { avatarUrlForSlug } from '../../../services/utils/avatar-url';

/**
 * Avatar utilisateur partagé.
 *
 * Affiche la photo de profil résolue depuis le `slug` (endpoint blob public, cf.
 * `avatarUrlForSlug`) et bascule sur un fallback initiale (lettre + couleur dérivée
 * du nom) si aucun slug n'est disponible OU si l'image échoue à charger (404 = pas
 * de photo). Signal-first / OnPush, sans état muté en async.
 *
 * Usage : `<app-avatar [slug]="user.slug" [username]="user.username" [size]="40" />`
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
        <img class="avatar-img" [src]="src()" alt="" loading="lazy" (error)="onError()" />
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
        font-weight: 700;
        line-height: 1;
        box-shadow: var(--shadow-xs);
        user-select: none;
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

  /** Bascule sur le fallback initiale après un échec de chargement de l'image. */
  private readonly imageFailed = signal(false);

  public readonly src = computed(() => avatarUrlForSlug(this.slug()));

  public readonly showImage = computed(() => this.src() !== null && !this.imageFailed());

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
    this.imageFailed.set(true);
  }
}
