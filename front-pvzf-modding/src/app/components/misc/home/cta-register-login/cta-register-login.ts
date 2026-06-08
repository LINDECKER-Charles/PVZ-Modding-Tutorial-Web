import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'app-cta-register-login',
  imports: [RouterLink, TranslateModule],
  templateUrl: './cta-register-login.html',
  styleUrl: './cta-register-login.css',
})
export class CtaRegisterLogin {}
