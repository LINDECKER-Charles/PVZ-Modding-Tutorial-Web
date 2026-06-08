import { CommonModule, isPlatformBrowser } from '@angular/common';
import { Component, inject, OnInit, PLATFORM_ID } from '@angular/core';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { SecurityRequestService } from '../../../services/request/user/security-request.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-verify-email',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, TranslateModule,  LocLinkPipe],
  templateUrl: './verify-email.component.html',
  styleUrl: './verify-email.component.css'
})
export class VerifyEmailComponent implements OnInit {

  public loading: boolean = true;

  public errorMessage: string | null = null;
  public successMessage: string | null = null;

  private platformId = inject(PLATFORM_ID);
  private securityRequest: SecurityRequestService = inject(SecurityRequestService);
  private route: ActivatedRoute = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  ngOnInit(): void {
    if (isPlatformBrowser(this.platformId)){
      const token = this.route.snapshot.queryParamMap.get('token');
      if (!token) {
        this.loading = false;
        this.errorMessage = this.translate.instant('auth.verifyEmail.errorNoToken');
        return;
      }
      this.securityRequest.verifyEmail(token).subscribe({
        next: (response) => {
          this.loading = false;
          this.successMessage = response.message;
        },
        error: (error) => {
          this.loading = false;
          if (error.error && error.error.message) {
            console.log(error);
            this.errorMessage = error.error.message;
          } else {
            this.errorMessage = this.translate.instant('auth.verifyEmail.errorGeneric');
          }
        }
      })
     }

  }
}
