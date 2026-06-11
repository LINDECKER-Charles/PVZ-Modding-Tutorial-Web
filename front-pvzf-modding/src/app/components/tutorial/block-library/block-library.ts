import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { CalloutComponent, CalloutMode } from '../../shared/callout/callout';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import {
  CALLOUT_FAMILIES,
  calloutFamilyKey,
  calloutsByFamily,
} from '../../../models/tutorial/callout-catalog';

/**
 * Vitrine publique des blocs (`/tutorial/blocks`) — le différenciateur.
 * Présente les 11 callouts groupés par famille avec un bascule rich/compact
 * pour démontrer les deux densités, plus un rappel que les blocs Média
 * (code/vidéo) sont des types de bloc à part entière.
 */
@Component({
  selector: 'app-tutorial-block-library',
  standalone: true,
  imports: [RouterLink, TranslateModule, CalloutComponent, PvzfSpriteComponent,  LocLinkPipe],
  templateUrl: './block-library.html',
  styleUrl: './block-library.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BlockLibraryComponent {
  protected readonly mode = signal<CalloutMode>('rich');

  protected readonly families = CALLOUT_FAMILIES.map((family) => ({
    family,
    labelKey: calloutFamilyKey(family),
    variants: calloutsByFamily(family),
  }));

  protected setMode(mode: CalloutMode): void {
    this.mode.set(mode);
  }
}
