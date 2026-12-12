import { ChangeDetectionStrategy, Component, Input } from '@angular/core';

import { RouterLink } from "@angular/router";
import { TranslateModule } from '@ngx-translate/core';
import { siteConfig } from '../../../site.config';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';

@Component({
  selector: 'app-footer',
  standalone: true,
  imports: [RouterLink, TranslateModule, LocLinkPipe, PvzfSpriteComponent],
  templateUrl: './footer.component.html',
  styleUrl: './footer.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FooterComponent {
  public currentYear = new Date().getFullYear();

  @Input() title: string = siteConfig.name;
}
