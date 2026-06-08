import {CommonModule, isPlatformBrowser} from '@angular/common';
import {Component, inject, OnInit, PLATFORM_ID, signal} from '@angular/core';
import { RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { SecurityRequestService } from '../../../services/request/user/security-request.service';
import { UserModel } from '../../../models/user/user.model';
import { RevealDirective } from '../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-confirm-email',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, TranslateModule,  LocLinkPipe],
  templateUrl: './confirm-email.component.html',
  styleUrl: './confirm-email.component.css'
})
export class ConfirmEmailComponent implements OnInit {


  public cooldown = signal(0);
  public cooldownInterval: any = null;
  public isLoading: boolean = false;
  public user: UserModel | null = null;
  public successMessage: string | null = null;
  public errorMessage: string | null = null;

  private platformId = inject(PLATFORM_ID);
  private securityRequest: SecurityRequestService = inject(SecurityRequestService);
  private readonly translate = inject(TranslateService);

  ngOnInit(): void {
    this.sendVerificationEmail();
  }

  public resendEmail(): void {
    if (this.cooldown() > 0) return;
    this.sendVerificationEmail();
  }

  private sendVerificationEmail(): void {
    if(isPlatformBrowser(this.platformId)){
      console.log('send mail');
      this.isLoading = true;
      this.securityRequest.sendVerificationEmail().subscribe({
        next: (response) => {
          this.successMessage = response.message;
          this.errorMessage = null;
          this.cooldown.set(30);
          this.cooldownTick();
          this.isLoading = false;

        },
        error: (error) => {
          this.errorMessage = error.error?.message || this.translate.instant('auth.confirmEmail.errorTooManyRequests');
          this.successMessage = null;
          this.cooldown.set(10);
          this.cooldownTick();
          this.isLoading = false;
        }
      })
    }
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
