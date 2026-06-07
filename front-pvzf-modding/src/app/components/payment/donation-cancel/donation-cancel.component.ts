import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';
import { RouterModule } from '@angular/router';
import { RevealDirective } from '../../../directives/reveal.directive';

@Component({
  selector: 'app-donation-cancel',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective],
  templateUrl: './donation-cancel.component.html',
})
export class DonationCancelComponent {}
