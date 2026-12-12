import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { ResponseStatusService } from '../../../services/meta/response-status.service';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';

/**
 * Page 404 localisée (`/:lang/**`) : vrai statut 404 côté serveur (pas de soft 404 ni de
 * redirection vers l'accueil), `noindex` via les données de route, liens crawlables
 * vers les rubriques principales.
 */
@Component({
  selector: 'app-not-found',
  standalone: true,
  imports: [RouterLink, TranslateModule, LocLinkPipe, PvzfSpriteComponent],
  templateUrl: './not-found.component.html',
  styleUrl: './not-found.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotFoundComponent {
  constructor() {
    inject(ResponseStatusService).notFound();
  }
}
