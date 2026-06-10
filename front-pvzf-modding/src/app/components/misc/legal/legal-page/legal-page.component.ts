import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

/**
 * Section d'une page légale, entièrement pilotée par clés i18n :
 * un titre (h2), des paragraphes `p1..pN` et une liste optionnelle d'items.
 */
export interface LegalSection {
  readonly id: string;
  readonly titleKey: string;
  readonly paragraphKeys: readonly string[];
  readonly itemKeys: readonly string[];
}

/**
 * Construit une section à partir d'un préfixe i18n (ex. `legal.privacy.sections.data`),
 * d'un nombre de paragraphes (`p1..pN`) et d'items optionnels (`items.<nom>`).
 */
export function legalSection(
  base: string,
  paragraphCount: number,
  items: readonly string[] = [],
): LegalSection {
  return {
    id: base.replace(/\./g, '-'),
    titleKey: `${base}.title`,
    paragraphKeys: Array.from({ length: paragraphCount }, (_, i) => `${base}.p${i + 1}`),
    itemKeys: items.map((item) => `${base}.items.${item}`),
  };
}

/**
 * Rendu partagé des pages légales (mentions, confidentialité, CGU) :
 * structure accessible (main > article > sections h2), zéro texte en dur.
 */
@Component({
  selector: 'app-legal-page',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './legal-page.component.html',
  styleUrl: './legal-page.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LegalPageComponent {
  readonly titleKey = input.required<string>();
  readonly updatedKey = input.required<string>();
  readonly introKey = input.required<string>();
  readonly sections = input.required<readonly LegalSection[]>();
}
