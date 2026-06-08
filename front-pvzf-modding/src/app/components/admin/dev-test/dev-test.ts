import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

import { AdminPanel } from '../admin-dashboard/components/admin-panel/admin-panel';
import { RevealDirective } from '../../../directives/reveal.directive';
import { LangDetectionTest } from './lang-detection-test/lang-detection-test';

/**
 * Page d'outils de développement (admin). Conteneur de « modules » de test ;
 * premier module : inspection de la détection de langue.
 */
@Component({
  selector: 'app-dev-test',
  standalone: true,
  imports: [TranslateModule, AdminPanel, RevealDirective, LangDetectionTest],
  templateUrl: './dev-test.html',
  styleUrl: './dev-test.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DevTest {}
