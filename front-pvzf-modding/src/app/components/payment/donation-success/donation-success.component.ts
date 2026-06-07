import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';
import { RouterModule } from '@angular/router';
import { RevealDirective } from '../../../directives/reveal.directive';

@Component({
  selector: 'app-donation-success',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective],
  templateUrl: './donation-success.component.html',
})
export class DonationSuccessComponent {}
