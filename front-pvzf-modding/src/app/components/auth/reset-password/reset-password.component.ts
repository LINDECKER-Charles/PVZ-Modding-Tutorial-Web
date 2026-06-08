import { CommonModule } from '@angular/common';
import {Component, inject, OnInit} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { SecurityRequestService } from '../../../services/request/user/security-request.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-reset-password',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule, RevealDirective, PasswordInputComponent, TranslateModule,  LocLinkPipe],
  templateUrl: './reset-password.component.html',
  styleUrl: './reset-password.component.css'
})
export class ResetPasswordComponent implements OnInit{

  public errorMessage: string = "";
  public successMessage: string = "";
  public passwordMismatch: boolean = false;
  public password: string = "";
  public confirmPassword: string = "";

  private securityService: SecurityRequestService = inject(SecurityRequestService);
  private route: ActivatedRoute = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  ngOnInit(): void {
    const token = this.route.snapshot.queryParamMap.get('token');
    if (!token) {
      console.log("No token provided, redirecting to login.");
    }
  }

  onSumbit(){
    const token: string | null = this.route.snapshot.queryParamMap.get('token');
    if (!token) {
      this.errorMessage = this.translate.instant('auth.resetPassword.errorNoToken');
      return;
    }
    if(this.password !== this.confirmPassword){
      this.passwordMismatch = true;
      return;
    }else{
      this.passwordMismatch = false;
    }
    this.securityService.changePassword(token, this.password).subscribe({
      next: () => {
        this.successMessage = this.translate.instant('auth.resetPassword.successMessage');
      },
      error: () => {
        this.errorMessage = this.translate.instant('auth.resetPassword.errorInvalidSession');
      },
    })
  }
}
