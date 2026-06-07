import { CommonModule } from '@angular/common';
import {Component, inject, signal} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { SecurityRequestService } from '../../../services/request/user/security-request.service';
import { RevealDirective } from '../../../directives/reveal.directive';

@Component({
  selector: 'app-forgot-password',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective],
  templateUrl: './forgot-password.component.html',
  styleUrl: './forgot-password.component.css'
})
export class ForgotPasswordComponent {

  public email: string = '';
  public cooldown = signal(0);
  public cooldownInterval: any = null;
  public successMessage: string = '';
  public errorMessage: string = '';
  public isLoading: boolean = false;

  private securityService: SecurityRequestService = inject(SecurityRequestService);

  public onSubmit(): void {
    this.isLoading = true;
    console.log(this.isLoading);
    this.securityService.sendPasswordResetEmail(this.email).subscribe({
      next: (response) => {
        console.log(response);
        this.cooldown.set(90);
        this.cooldownTick();
        this.successMessage = "Le mail de réinitialisation a été envoyé !";
        this.isLoading = false;
      },
      error: (error) => {
        console.error(error);
        this.errorMessage = "Trop de tentative ! Ressayer plus tard.";
        this.cooldown.set(30);
        this.cooldownTick();
        this.isLoading = false;
      }
    })
  }

  private cooldownTick(): void {
    this.cooldownInterval = setInterval(() => {
      this.cooldown.update(v => v - 1);

      if (this.cooldown() <= 0) {
        clearInterval(this.cooldownInterval);
        this.cooldownInterval = null;
      }
    }, 1000);
  }
}
