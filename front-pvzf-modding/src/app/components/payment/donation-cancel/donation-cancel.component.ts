import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { RevealDirective } from '../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-donation-cancel',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, TranslateModule,  LocLinkPipe],
  templateUrl: './donation-cancel.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DonationCancelComponent {}
