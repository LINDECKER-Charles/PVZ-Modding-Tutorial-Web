import { ChangeDetectionStrategy, Component } from '@angular/core';

import {
  LegalPageComponent,
  LegalSection,
  legalSection,
} from '../legal-page/legal-page.component';

const BASE = 'legal.privacy.sections';

const SECTIONS: readonly LegalSection[] = [
  legalSection(`${BASE}.controller`, 1),
  legalSection(`${BASE}.data`, 1, ['account', 'profile', 'content', 'technical', 'donations', 'prefs']),
  legalSection(`${BASE}.purposes`, 1, ['service', 'security', 'moderation', 'communication', 'legal']),
  legalSection(`${BASE}.bases`, 1, ['contract', 'legitimate', 'consent', 'legal']),
  legalSection(`${BASE}.retention`, 1, ['account', 'content', 'logs', 'donations']),
  legalSection(`${BASE}.rights`, 2),
  legalSection(`${BASE}.recipients`, 2),
  legalSection(`${BASE}.cookies`, 3),
  legalSection(`${BASE}.contact`, 1),
];

/** Page « Politique de confidentialité » : RGPD (données, finalités, bases, droits) + cookies. */
@Component({
  selector: 'app-privacy-policy',
  standalone: true,
  imports: [LegalPageComponent],
  template: `
    <app-legal-page
      titleKey="legal.privacy.title"
      updatedKey="legal.privacy.updated"
      introKey="legal.privacy.intro"
      [sections]="sections"
    />
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PrivacyPolicyComponent {
  protected readonly sections = SECTIONS;
}
