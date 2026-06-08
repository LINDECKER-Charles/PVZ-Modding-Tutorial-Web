import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { RevealDirective } from '../../../directives/reveal.directive';

@Component({
  selector: 'app-donation-cancel',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, TranslateModule],
  templateUrl: './donation-cancel.component.html',
})
export class DonationCancelComponent {}
