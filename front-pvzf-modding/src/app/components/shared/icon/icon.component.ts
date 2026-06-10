import { ChangeDetectionStrategy, Component, computed, Input, signal } from '@angular/core';

export type IconName =
  | 'eye'
  | 'eye-off'
  | 'bookmark'
  | 'flag'
  | 'image'
  | 'link'
  | 'globe'
  | 'clock';

/**
 * Jeu d'icônes SVG partagé (charte PvZ — pas d'émoji).
 *
 * Chaque icône est un fragment de `path`/`circle`/`line`/`rect` rendu dans un
 * `viewBox 0 0 24 24`, `fill=none`, `stroke=currentColor` → thémable clair/sombre.
 *
 * Les enfants SVG sont rendus directement dans le template (`@switch`) plutôt que
 * via `[innerHTML]` : poser `innerHTML` sur un `SVGSVGElement` lève `NotYetImplemented`
 * côté SSR, et le rendu direct évite tout passage par le `DomSanitizer`.
 *
 * a11y : décoratif par défaut (`aria-hidden="true"`). Pour une icône porteuse de
 * sens isolée, passer `[decorative]="false"` et fournir un `label` (rôle img).
 * En pratique on préfère poser l'`aria-label` sur le contrôle parent.
 */
@Component({
  selector: 'app-icon',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg
      xmlns="http://www.w3.org/2000/svg"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="2"
      stroke-linecap="round"
      stroke-linejoin="round"
      [attr.aria-hidden]="isDecorative() ? 'true' : null"
      [attr.role]="isDecorative() ? null : 'img'"
      [attr.aria-label]="isDecorative() ? null : ariaLabel()"
    >
      @switch (iconName()) {
        @case ('eye') {
          <path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12Z" />
          <circle cx="12" cy="12" r="3" />
        }
        @case ('eye-off') {
          <path d="M9.88 9.88a3 3 0 1 0 4.24 4.24" />
          <path d="M10.73 5.08A10.43 10.43 0 0 1 12 5c7 0 10 7 10 7a13.16 13.16 0 0 1-1.67 2.68" />
          <path d="M6.61 6.61A13.526 13.526 0 0 0 2 12s3 7 10 7a9.74 9.74 0 0 0 5.39-1.61" />
          <line x1="2" y1="2" x2="22" y2="22" />
        }
        @case ('bookmark') {
          <path d="M19 21l-7-5-7 5V5a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2z" />
        }
        @case ('flag') {
          <path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z" />
          <line x1="4" y1="22" x2="4" y2="15" />
        }
        @case ('image') {
          <rect x="3" y="3" width="18" height="18" rx="2" ry="2" />
          <circle cx="8.5" cy="8.5" r="1.5" />
          <path d="M21 15l-5-5L5 21" />
        }
        @case ('link') {
          <path d="M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71" />
          <path d="M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71" />
        }
        @case ('globe') {
          <circle cx="12" cy="12" r="10" />
          <line x1="2" y1="12" x2="22" y2="12" />
          <path d="M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z" />
        }
        @case ('clock') {
          <circle cx="12" cy="12" r="10" />
          <polyline points="12 6 12 12 16 14" />
        }
      }
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      width: 1em;
      height: 1em;
      line-height: 1;
    }
    svg {
      width: 100%;
      height: 100%;
    }
  `,
})
export class IconComponent {
  private readonly nameSignal = signal<IconName>('eye');
  private readonly decorativeSignal = signal<boolean>(true);
  private readonly labelSignal = signal<string | undefined>(undefined);

  @Input({ required: true })
  set name(value: IconName) {
    this.nameSignal.set(value);
  }

  /** Décoratif (par défaut). `false` => rôle img + aria-label requis. */
  @Input()
  set decorative(value: boolean) {
    this.decorativeSignal.set(value);
  }

  /** Libellé accessible quand l'icône n'est pas décorative. */
  @Input()
  set label(value: string | undefined) {
    this.labelSignal.set(value);
  }

  protected readonly iconName = this.nameSignal.asReadonly();
  protected readonly isDecorative = this.decorativeSignal.asReadonly();
  protected readonly ariaLabel = this.labelSignal.asReadonly();
}
