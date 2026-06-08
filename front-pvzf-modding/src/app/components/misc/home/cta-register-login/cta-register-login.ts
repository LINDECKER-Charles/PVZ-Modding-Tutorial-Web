import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-cta-register-login',
  imports: [RouterLink, TranslateModule,  LocLinkPipe],
  templateUrl: './cta-register-login.html',
  styleUrl: './cta-register-login.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CtaRegisterLogin {}
