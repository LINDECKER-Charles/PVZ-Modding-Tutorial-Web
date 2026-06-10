import { ChangeDetectionStrategy, Component } from '@angular/core';

import {
  LegalPageComponent,
  LegalSection,
  legalSection,
} from '../legal-page/legal-page.component';

const BASE = 'legal.notice.sections';

const SECTIONS: readonly LegalSection[] = [
  legalSection(`${BASE}.editor`, 2),
  legalSection(`${BASE}.director`, 1),
  legalSection(`${BASE}.hosting`, 1),
  legalSection(`${BASE}.contact`, 1),
  legalSection(`${BASE}.ip`, 2),
  legalSection(`${BASE}.liability`, 2),
];

/** Page « Mentions légales » : éditeur, directeur de publication, hébergeur, PI, responsabilité. */
@Component({
  selector: 'app-legal-notice',
  standalone: true,
  imports: [LegalPageComponent],
  template: `
    <app-legal-page
      titleKey="legal.notice.title"
      updatedKey="legal.notice.updated"
      introKey="legal.notice.intro"
      [sections]="sections"
    />
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LegalNoticeComponent {
  protected readonly sections = SECTIONS;
}
