import { ChangeDetectionStrategy, Component } from '@angular/core';

import {
  LegalPageComponent,
  LegalSection,
  legalSection,
} from '../legal-page/legal-page.component';

const BASE = 'legal.terms.sections';

const SECTIONS: readonly LegalSection[] = [
  legalSection(`${BASE}.object`, 1),
  legalSection(`${BASE}.account`, 2),
  legalSection(`${BASE}.content`, 2),
  legalSection(`${BASE}.conduct`, 1, ['illegal', 'harassment', 'infringement', 'security', 'spam']),
  legalSection(`${BASE}.ownership`, 2),
  legalSection(`${BASE}.termination`, 1),
  legalSection(`${BASE}.law`, 1),
];

/** Page « Conditions générales d'utilisation » : compte, contenu, modération, résiliation. */
@Component({
  selector: 'app-terms',
  standalone: true,
  imports: [LegalPageComponent],
  template: `
    <app-legal-page
      titleKey="legal.terms.title"
      updatedKey="legal.terms.updated"
      introKey="legal.terms.intro"
      [sections]="sections"
    />
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TermsComponent {
  protected readonly sections = SECTIONS;
}
